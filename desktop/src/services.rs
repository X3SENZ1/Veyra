use crate::{win, Res};
use libloading::Library;
use serde_json::{json, Value};
use std::{
    ffi::{c_char, c_void, CString},
    path::PathBuf,
    sync::{Mutex, OnceLock},
    thread::sleep,
    time::Duration,
};

// CPython must stay loaded until process exit, including between toggles.
static PY: OnceLock<Res<Library>> = OnceLock::new();
fn python(code: &str) -> Res<()> {
    let code = CString::new(code).map_err(|_| "Недопустимая настройка")?;
    let err = |_: libloading::Error| "Не удалось загрузить встроенный модуль Telegram".to_string();
    unsafe {
        let lib = PY
            .get_or_init(|| {
                let lib = Library::new(runtime().join("tg/python313.dll")).map_err(err)?;
                let init = lib
                    .get::<unsafe extern "C" fn(i32)>(b"Py_InitializeEx\0")
                    .map_err(err)?;
                let release = lib
                    .get::<unsafe extern "C" fn() -> *mut c_void>(b"PyEval_SaveThread\0")
                    .map_err(err)?;
                init(0);
                release();
                Ok(lib)
            })
            .as_ref()
            .map_err(Clone::clone)?;
        let enter = lib
            .get::<unsafe extern "C" fn() -> i32>(b"PyGILState_Ensure\0")
            .map_err(err)?;
        let leave = lib
            .get::<unsafe extern "C" fn(i32)>(b"PyGILState_Release\0")
            .map_err(err)?;
        let run = lib
            .get::<unsafe extern "C" fn(*const c_char, *mut c_void) -> i32>(
                b"PyRun_SimpleStringFlags\0",
            )
            .map_err(err)?;
        let state = enter();
        let result = run(code.as_ptr(), std::ptr::null_mut());
        leave(state);
        if result != 0 {
            return Err("Ошибка встроенного модуля Telegram".into());
        }
    }
    Ok(())
}

fn settings(store: bool) -> Res<Value> {
    let file = win::data().join("telegram.dat");
    if file.exists() {
        let data = win::crypt(
            std::fs::read(file).map_err(|_| "Ошибка чтения TGWSProxy")?,
            false,
        )?;
        return serde_json::from_slice(&data).map_err(|_| "Ошибка настроек Telegram".into());
    }
    let mut cfg: Value = std::env::var_os("APPDATA")
        .and_then(|a| std::fs::read(PathBuf::from(a).join(r"TgWsProxy\config.json")).ok())
        .and_then(|b| serde_json::from_slice::<Value>(&b).ok())
        .filter(Value::is_object)
        .unwrap_or(json!({}));
    if !store {
        return Ok(cfg);
    }
    if !valid_secret(&cfg) {
        let mut key = [0u8; 16];
        getrandom::fill(&mut key).map_err(|_| "Ошибка создания ключа Telegram")?;
        cfg["secret"] = json!(key.iter().map(|b| format!("{b:02x}")).collect::<String>());
    }
    win::save(
        "telegram.dat",
        &win::crypt(cfg.to_string().into_bytes(), true)?,
    )?;
    Ok(cfg)
}
fn valid_secret(cfg: &Value) -> bool {
    cfg["secret"]
        .as_str()
        .is_some_and(|s| s.len() == 32 && s.bytes().all(|c| c.is_ascii_hexdigit()))
}
fn port(cfg: &Value) -> u16 {
    cfg["port"]
        .as_u64()
        .and_then(|p| u16::try_from(p).ok())
        .or_else(|| cfg["port"].as_str()?.parse().ok())
        .filter(|p| *p > 0)
        .unwrap_or(1443)
}
static TG: Mutex<Option<u16>> = Mutex::new(None);
pub fn telegram_status() -> (bool, u16) {
    let p = *TG.lock().unwrap();
    static CACHED: OnceLock<u16> = OnceLock::new();
    let port = p.unwrap_or_else(|| {
        *CACHED.get_or_init(|| settings(false).map(|v| port(&v)).unwrap_or(1443))
    });
    (
        p.is_some() && win::listener(port) == Some(std::process::id()),
        port,
    )
}
pub fn open_telegram() -> Res<()> {
    let cfg = settings(true)?;
    if !telegram_status().0 || !valid_secret(&cfg) {
        return Err("Сначала включи TGWSProxy".into());
    }
    let link = format!(
        "tg://proxy?server=127.0.0.1&port={}&secret=dd{}",
        port(&cfg),
        cfg["secret"].as_str().unwrap()
    );
    win::open_link(&link)
}
pub fn telegram(on: bool) -> Res<()> {
    let mut active = TG.lock().unwrap();
    if let Some(p) = *active {
        if on && win::listener(p) == Some(std::process::id()) {
            return Ok(());
        }
        python("stop_proxy()")?;
        *active = None;
    }
    if !on {
        return Ok(());
    }
    let cfg = settings(true)?;
    start(&cfg, &mut active)
}
fn start(cfg: &Value, active: &mut Option<u16>) -> Res<()> {
    let p = port(cfg);
    if !valid_secret(cfg) {
        return Err("Некорректный ключ Telegram".into());
    }
    if win::listener(p).is_some() {
        return Err(format!("Порт {p} занят. Закрой другой прокси в трее."));
    }
    python(include_str!("../modules/telegram.py"))?;
    let data = serde_json::to_string(&cfg.to_string()).unwrap();
    python(&format!(
        "_cfg=json.loads({data})\nstart_proxy({p},_cfg['secret'],_cfg)\ndel _cfg"
    ))?;
    for _ in 0..80 {
        if win::listener(p) == Some(std::process::id()) {
            *active = Some(p);
            return Ok(());
        }
        sleep(Duration::from_millis(75));
    }
    python("stop_proxy()")?;
    Err("Прокси Telegram не открыл порт".into())
}

pub const PROFILES: &str = include_str!("../modules/profiles.txt");
pub fn profile(options: &str) -> Res<usize> {
    let mut ids = options
        .split_ascii_whitespace()
        .filter_map(|s| s.strip_prefix("zap-"));
    let Some(id) = ids.next() else { return Ok(0) };
    if ids.next().is_none() && !id.is_empty() && id.bytes().all(|b| b.is_ascii_digit()) {
        if let Ok(index) = id.parse::<usize>() {
            if index < PROFILES.lines().count() {
                return Ok(index);
            }
        }
    }
    Err("Неизвестный профиль Zapret".into())
}
#[test]
fn profile_selection() {
    assert_eq!(profile("tray 2.0.0").unwrap(), 0);
    for i in 0..PROFILES.lines().count() {
        assert_eq!(
            profile(&format!("tray zap-{i} look=0.auto.0.1")).unwrap(),
            i
        )
    }
    for bad in ["zap-24", "zap-0 zap-2", "zap--1", "zap-", "zap-ALT"] {
        assert!(profile(bad).is_err())
    }
}
struct Network {
    index: usize,
    process: win::Owned,
    stop: win::Owned,
}
impl Drop for Network {
    fn drop(&mut self) {
        self.stop.signal();
    }
}
static NET: Mutex<Option<Network>> = Mutex::new(None);
pub fn running() -> bool {
    NET.lock()
        .unwrap()
        .as_ref()
        .is_some_and(|n| !n.process.done(0))
}
pub fn active_profile() -> Option<usize> {
    NET.lock()
        .unwrap()
        .as_ref()
        .filter(|n| !n.process.done(0))
        .map(|n| n.index)
}
pub fn zap(on: bool, index: usize) -> Res<()> {
    let mut slot = NET.lock().unwrap();
    if let Some(n) = slot.as_ref() {
        if !n.process.done(0) {
            if on {
                return Ok(());
            }
            n.stop.signal();
            if !n.process.done(4500) {
                return Err("Модуль Zapret ещё завершает работу".into());
            }
        }
        *slot = None;
    }
    if !on {
        return Ok(());
    }
    let exe = win::root().join("network/VeyraNetwork.exe");
    if !exe.is_file() {
        return Err("Не найден модуль VeyraNetwork".into());
    }
    use sha2::{Digest, Sha256};
    const FILES: &[(&str, &str)] = include!(concat!(env!("OUT_DIR"), "/network.rs"));
    if FILES.is_empty() {
        return Err("Модуль Zapret не входил в эту сборку".into());
    }
    for (name, expected) in FILES {
        let file = exe.parent().unwrap().join(name);
        let bytes = std::fs::read(file).map_err(|_| format!("Не найден файл Zapret {name}"))?;
        if format!("{:x}", Sha256::digest(bytes)) != *expected {
            return Err(format!("Изменён файл Zapret {name}"));
        }
    }
    let mut bytes = [0u8; 8];
    getrandom::fill(&mut bytes).map_err(|_| "Ошибка создания события")?;
    let key = u64::from_ne_bytes(bytes);
    let stop = win::event(&format!("stop-{key}"), true)?;
    let ready = win::event(&format!("ready-{key}"), true)?;
    let process = win::elevated_file(&exe, &format!("{} {key} {index}", std::process::id()))?;
    let n = Network {
        index,
        process,
        stop,
    };
    for _ in 0..150 {
        if n.process.done(0) {
            break;
        }
        if ready.done(100) && !n.process.done(250) {
            *slot = Some(n);
            return Ok(());
        }
    }
    Err("Zapret не запустился. Проверь WinDivert и закрой другие экземпляры Zapret.".into())
}
fn runtime() -> PathBuf {
    #[cfg(test)]
    if let Some(p) = std::env::var_os("VEYRA_TEST_ROOT") {
        return p.into();
    }
    win::root()
}
#[cfg(test)]
#[test]
#[ignore = "Requires packaged runtime"]
fn loopback() {
    let socket = std::net::TcpListener::bind("127.0.0.1:0").unwrap();
    let p = socket.local_addr().unwrap().port();
    let cfg =
        json!({"port":p,"secret":"0102030405060708090a0b0c0d0e0f10","pool_size":0,"cfproxy":false});
    let mut owned = None;
    assert!(start(&cfg, &mut owned).is_err());
    drop(socket);
    python("import sys; sys.dont_write_bytecode=True\nfrom proxy import tg_ws_proxy as server\nserver.start_cfproxy_domain_refresh=lambda:None\nasync def skip(): pass\nserver.ws_pool.warmup=server.cf_worker_pool.warmup=skip").unwrap();
    for _ in 0..2 {
        start(&cfg, &mut owned).unwrap();
        assert_eq!(win::listener(p), Some(std::process::id()));
        python("stop_proxy()").unwrap();
        assert!(win::listener(p).is_none());
    }
}
