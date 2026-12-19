#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]
mod engine;
mod probe;
mod profiles;
mod services;
mod win;
use profiles::{Profile, Subscription};
use serde_json::{json, Value as V};
use std::sync::{
    atomic::{AtomicBool, Ordering::*},
    Arc, Mutex,
};
use tauri::{Emitter, Manager};
type Res<T> = Result<T, String>;
#[derive(Default)]
struct Library {
    active: Subscription,
    draft: Option<Subscription>,
    items: Vec<Profile>,
    session: Option<engine::Session>,
    error: String,
    opts: String,
}
impl Library {
    fn clean(&mut self) {
        if self.session.as_ref().is_some_and(|s| s.worker.done(0)) {
            self.session = None
        }
    }
    fn snapshot(&self) -> V {
        json!({"items":self.items,"selected":self.draft.as_ref().unwrap_or(&self.active).index,"draft":self.draft.is_some(),"saved":!self.active.link.is_empty(),"zapProfiles":services::PROFILES.lines().collect::<Vec<_>>(),"options":self.opts,"error":self.error})
    }
    fn load() -> Self {
        let mut lib = Self {
            opts: std::fs::read_to_string(win::data().join("interface.txt")).unwrap_or_default(),
            ..Default::default()
        };
        match profiles::load() {
            Ok(s) => {
                lib.items = profiles::parse(&s.body);
                lib.active = s;
                if lib.active.index >= lib.items.len() {
                    lib.active.index = 0;
                }
            }
            Err(e) => lib.error = e,
        }
        lib
    }
    fn replace(&mut self, mut sub: Subscription, refresh: bool) -> Res<V> {
        let items = profiles::parse(&sub.body);
        if items.is_empty() {
            return Err("Нет подходящих серверов".into());
        }
        let old = self.items.get(self.active.index);
        let selected = old.and_then(|p| {
            let matches: Vec<_> = items
                .iter()
                .enumerate()
                .filter(|(_, v)| v.name == p.name)
                .collect();
            if matches.len() == 1 {
                Some(matches[0].0)
            } else {
                matches
                    .into_iter()
                    .find(|(_, v)| {
                        v.host == p.host
                            && v.protocol == p.protocol
                            && v.port == p.port
                            && v.protection == p.protection
                            && v.transport == p.transport
                    })
                    .map(|(i, _)| i)
            }
        });
        sub.index = selected.unwrap_or(0);
        if refresh && selected.is_some() {
            sub.save()?;
            self.active = sub;
            self.draft = None
        } else {
            self.draft = Some(sub)
        }
        self.items = items;
        self.error.clear();
        Ok(self.snapshot())
    }
}
#[derive(Default)]
struct State {
    lib: Mutex<Library>,
    check: Mutex<Option<Arc<AtomicBool>>>,
    busy: AtomicBool,
}
impl State {
    fn cancel(&self) {
        if let Some(token) = self.check.lock().unwrap().take() {
            token.store(true, Relaxed)
        }
    }
}
fn call(app: &tauri::AppHandle, op: &str, arg: V) -> Res<V> {
    let state = app.state::<State>();
    if op == "cancel" {
        state.cancel();
        return Ok(V::Null);
    }
    if op == "probe" {
        let jobs = {
            let lib = state.lib.lock().unwrap();
            let index = arg["index"].as_u64();
            lib.items
                .iter()
                .cloned()
                .enumerate()
                .filter(|(i, _)| index.is_none_or(|v| v == *i as u64))
                .collect()
        };
        let seq = arg["seq"].as_u64().unwrap_or(0);
        state.cancel();
        let token = Arc::new(AtomicBool::new(false));
        *state.check.lock().unwrap() = Some(token.clone());
        probe::run(jobs, token, |i, r| {
            let _ = app.emit("sample", json!({"seq":seq,"index":i,"reading":r}));
        })?;
        return Ok(V::Null);
    }
    if op == "status" {
        let net = win::network()?;
        let elapsed = {
            let Ok(mut lib) = state.lib.try_lock() else {
                return Ok(V::Null);
            };
            lib.clean();
            lib.session.as_ref().map(|s| s.since.elapsed().as_secs())
        };
        let (tg, port) = services::telegram_status();
        return Ok(
            json!({"network":net,"direct":net.direct.as_ref().map(|d|&d.0),"seconds":elapsed,"zap":services::running(),"zapActive":services::active_profile(),"tg":tg,"port":port,"ready":tg}),
        );
    }
    if op == "init" {
        return Ok(state.lib.lock().unwrap().snapshot());
    }
    if state.busy.swap(true, SeqCst) {
        return Err("Дождись завершения операции".into());
    }
    struct Guard<'a>(&'a AtomicBool);
    impl Drop for Guard<'_> {
        fn drop(&mut self) {
            self.0.store(false, SeqCst);
        }
    }
    let _busy = Guard(&state.busy);
    let mut lib = state.lib.lock().unwrap();
    lib.clean();
    if matches!(op, "apply" | "fetch" | "refresh") && lib.session.is_some() {
        return Err("Сначала отключи VPN".into());
    }
    match op {
        "discard" => {
            if lib.draft.take().is_some() {
                lib.items = profiles::parse(&lib.active.body)
            }
        }
        "apply" => {
            let index = arg.as_u64().ok_or("Выбери сервер")? as usize;
            if index >= lib.items.len() {
                return Err("Сервер не найден".into());
            }
            let mut next = lib.draft.as_ref().unwrap_or(&lib.active).clone();
            next.index = index;
            next.save()?;
            lib.active = next;
            lib.draft = None;
        }
        "refresh" | "fetch" => {
            let refresh = op == "refresh";
            if refresh && lib.draft.is_some() {
                return Err("Сначала выбери сервер".into());
            }
            let link = if refresh {
                lib.active.link.clone()
            } else {
                arg.as_str().unwrap_or_default().trim().to_owned()
            };
            return lib.replace(profiles::fetch(link)?, refresh);
        }
        "prefs" => {
            let opts = arg.as_str().ok_or("Ошибка настроек")?;
            if opts.len() > 140
                || !opts
                    .chars()
                    .all(|c| c.is_ascii_alphanumeric() || ". -=".contains(c))
            {
                return Err("Неверные настройки".into());
            }
            services::profile(opts)?;
            win::save("interface.txt", opts.as_bytes())?;
            lib.opts = opts.to_owned();
        }
        "vpn" => {
            if let Some(session) = lib.session.take() {
                drop(session)
            } else {
                if lib.draft.is_some() || lib.items.is_empty() {
                    return Err("Выбери сервер".into());
                }
                state.cancel();
                lib.session = Some(engine::start()?)
            }
        }
        "zap" => services::zap(
            arg.as_bool().ok_or("Неверная команда")?,
            services::profile(&lib.opts).unwrap_or_default(),
        )?,
        "tg" => services::telegram(arg.as_bool().ok_or("Неверная команда")?)?,
        "tg_link" => services::open_telegram()?,
        _ => return Err("Неизвестная команда".into()),
    }
    Ok(lib.snapshot())
}
#[tauri::command]
async fn api(app: tauri::AppHandle, op: String, arg: V) -> Res<V> {
    tauri::async_runtime::spawn_blocking(move || call(&app, &op, arg))
        .await
        .map_err(|_| "Ошибка операции")?
}
fn show(app: &tauri::AppHandle) {
    if let Some(w) = app.get_webview_window("main") {
        let _ = w.show();
        let _ = w.unminimize();
        let _ = w.set_focus();
    }
}
fn quit(app: &tauri::AppHandle, confirm: bool) {
    let state = app.state::<State>();
    if state.busy.load(Relaxed) {
        show(app);
        let _ = app.emit("notice", "Дождись окончания операции");
        return;
    }
    let Ok(mut lib) = state.lib.try_lock() else {
        return;
    };
    lib.clean();
    if lib.session.is_some() && !confirm {
        show(app);
        let _ = app.emit("confirm-exit", ());
        return;
    }
    state.cancel();
    lib.session = None;
    drop(lib);
    let _ = services::zap(false, 0);
    let _ = services::telegram(false);
    app.exit(0);
}
#[tauri::command]
fn window_op(window: tauri::WebviewWindow, action: String) {
    let app = window.app_handle();
    match action.as_str() {
        "ready" => {
            #[cfg(debug_assertions)]
            if std::env::args().any(|a| a == "--ui-test") {
                let _=window.eval(r#"(async()=>{
 const el=id=>document.getElementById(id);
 try{
 const snapshot=await window.__TAURI__.core.invoke('api',{op:'init',arg:null});
 if(!snapshot.items.length||el('count').textContent!=='['+snapshot.items.length+']'||el('toast').textContent)throw Error();
 el('serversTab').click();
 if(document.querySelectorAll('.server').length!==snapshot.items.length)throw Error();
 el('prefs').click();document.querySelector('[data-tab="1"]').click();
 if(!el('settings').open||!el('sample'))throw Error();
  document.querySelector('[data-tab="3"]').click();
 if(!el('pane').innerText.includes('VeyraNetwork') || el('zapProfile').options.length!==24)throw Error();
 const prior=el('zapProfile').value;
 el('zapProfile').value='14';el('zapProfile').dispatchEvent(new Event('change',{bubbles:true}));
 document.querySelector('[data-tab="4"]').click();
 if(!el('tgLink'))throw Error();
 document.querySelector('[data-tab="3"]').click(); if(el('zapProfile').value!=='14')throw Error();
 el('cancel').click(); await new Promise(r=>setTimeout(r,80)); el('prefs').click();document.querySelector('[data-tab="3"]').click();
 if(el('zapProfile').value!==prior || !snapshot.options.split(' ').includes('zap-'+prior) && prior!=='0')throw Error();
 const target=prior==='14'?'23':'14';
 el('zapProfile').value=target;el('zapProfile').dispatchEvent(new Event('change',{bubbles:true}));
 el('save').click();
 for(let i=0;i<60 && el('settings').open;i++)await new Promise(r=>setTimeout(r,50));
 const saved=await window.__TAURI__.core.invoke('api',{op:'init',arg:null});
 if(el('settings').open || !saved.options.split(' ').includes('zap-'+target))throw Error();
 el('cancel').click();
 await window.__TAURI__.core.invoke('window_op',{action:'test-ok'});
 }catch{await window.__TAURI__.core.invoke('window_op',{action:'test-error'})}
 })()"#);
                return;
            }
            show(app)
        }
        #[cfg(debug_assertions)]
        "test-ok" | "test-error" => {
            if std::env::args().any(|a| a == "--ui-test") {
                println!("WebView test {action}");
                app.exit(if action == "test-ok" { 0 } else { 3 })
            }
        }
        "drag" => {
            let _ = window.start_dragging();
        }
        "min" => {
            let _ = window.minimize();
        }
        "close" => {
            let tray = app
                .state::<State>()
                .lib
                .try_lock()
                .map(|v| !v.opts.contains("quit"))
                .unwrap_or(true);
            if tray {
                let _ = window.hide();
            } else {
                quit(app, false)
            }
        }
        "exit" => quit(app, false),
        "confirm" => quit(app, true),
        _ => {}
    }
}
fn run() {
    use tauri::menu::{Menu, MenuItem};
    use tauri::tray::{MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent};
    let mut builder = tauri::Builder::default();
    if !(cfg!(debug_assertions) && std::env::args().any(|a| a == "--ui-test")) {
        builder = builder.plugin(tauri_plugin_single_instance::init(|app, _, _| show(app)));
    }
    builder
        .manage(State {
            lib: Mutex::new(Library::load()),
            ..Default::default()
        })
        .invoke_handler(tauri::generate_handler![api, window_op])
        .setup(|app| {
            #[cfg(debug_assertions)]
            if std::env::args().any(|a| a == "--ui-test") {
                let handle = app.handle().clone();
                std::thread::spawn(move || {
                    std::thread::sleep(std::time::Duration::from_secs(22));
                    handle.exit(4);
                });
            }
            let open = MenuItem::with_id(app, "open", "Открыть Veyra", true, None::<&str>)?;
            let exit = MenuItem::with_id(app, "exit", "Выход", true, None::<&str>)?;
            let menu = Menu::with_items(app, &[&open, &exit])?;
            TrayIconBuilder::new()
                .tooltip("Veyra VPN")
                .icon(app.default_window_icon().unwrap().clone())
                .menu(&menu)
                .show_menu_on_left_click(false)
                .on_menu_event(|app, event| {
                    if event.id.as_ref() == "exit" {
                        quit(app, false)
                    } else {
                        show(app)
                    }
                })
                .on_tray_icon_event(|tray, event| {
                    if matches!(
                        event,
                        TrayIconEvent::Click {
                            button: MouseButton::Left,
                            button_state: MouseButtonState::Up,
                            ..
                        }
                    ) {
                        show(tray.app_handle())
                    }
                })
                .build(app)?;
            Ok(())
        })
        .on_window_event(|w, e| {
            if let tauri::WindowEvent::CloseRequested { api, .. } = e {
                api.prevent_close();
                let app = w.app_handle();
                let tray = app
                    .state::<State>()
                    .lib
                    .try_lock()
                    .map(|v| !v.opts.contains("quit"))
                    .unwrap_or(true);
                if tray {
                    let _ = w.hide();
                } else {
                    quit(app, false)
                }
            }
        })
        .run(tauri::generate_context!())
        .expect("Cannot start Veyra");
}
#[cfg(debug_assertions)]
fn verify(routes: bool) -> Res<()> {
    let net = win::network()?;
    println!("Direct {} VPN {}", net.direct.is_some(), net.external);
    let s = profiles::load()?;
    let items = profiles::parse(&s.body);
    println!(
        "Profiles {} selection valid {}",
        items.len(),
        s.index < items.len()
    );
    engine::check()?;
    let mut invalid = 0;
    for p in &items {
        if engine::validate(engine::tun(p)).is_err() {
            invalid += 1
        }
    }
    println!("Invalid configs {}", invalid);
    if invalid != 0 {
        return Err("Invalid configs".into());
    }
    if routes {
        let rows = std::sync::Mutex::new(Vec::new());
        probe::run(
            items.iter().cloned().enumerate().collect(),
            std::sync::Arc::new(std::sync::atomic::AtomicBool::new(false)),
            |i, r| rows.lock().unwrap().push((i, r)),
        )?;
        let mut counts = std::collections::BTreeMap::new();
        for (i, r) in rows.into_inner().unwrap() {
            let key = format!(
                "{} {}",
                items[i].protection,
                if r.median.is_some() {
                    "ok"
                } else if r.first.is_some() {
                    "partial"
                } else {
                    &r.reason
                }
            );
            *counts.entry(key).or_insert(0) += 1;
            if r.first.unwrap_or(0) > 5500 {
                *counts.entry("late".into()).or_insert(0) += 1;
            }
        }
        println!("{counts:?}");
    }
    Ok(())
}
fn main() {
    let args: Vec<_> = std::env::args().skip(1).collect();
    #[cfg(debug_assertions)]
    if args
        .first()
        .is_some_and(|a| a == "--check" || a == "--routes")
    {
        if verify(args[0] == "--routes").is_err() {
            std::process::exit(1)
        }
        return;
    }
    #[cfg(debug_assertions)]
    if args.as_slice() == ["--network-test"] {
        if let Err(e) = services::zap(true, 0) {
            eprintln!("{e}");
            std::process::exit(5)
        }
        println!("Network module ready");
        std::thread::sleep(std::time::Duration::from_secs(3));
        let running = services::running();
        let stopped = services::zap(false, 0).is_ok() && !services::running();
        println!("Running after 3s = {running}, stopped = {stopped}");
        if !running || !stopped {
            std::process::exit(6)
        }
        return;
    }
    match args.as_slice() {
        [op, pid, key] if op == "--worker" => {
            if engine::worker(pid.parse().unwrap_or(0), key).is_err() {
                std::process::exit(2)
            }
        }
        #[cfg(debug_assertions)]
        [op] if op == "--ui-test" => {
            Subscription {
                link: "https://example.org/demo".into(),
                index: 0,
                body: "trojan://demo@example.org:443#Demo".into(),
            }
            .save()
            .unwrap();
            run()
        }
        [] => run(),
        _ => {}
    }
}
