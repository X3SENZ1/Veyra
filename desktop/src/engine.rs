use crate::{profiles, win, Res};
use serde_json::{json, Value};
use sha2::{Digest, Sha256};
use std::{
    io::Write,
    os::windows::process::CommandExt,
    path::PathBuf,
    process::{Child, Command, Stdio},
    thread::sleep,
    time::{Duration, Instant},
};
pub fn check() -> Res<()> {
    for (name, expected) in [
        (
            "xray.exe",
            "1CA7A2CF61BA2C5D20B21A80D405B57933939751081CB289F07BD8DDF7CC3185",
        ),
        (
            "wintun.dll",
            "E5DA8447DC2C320EDC0FC52FA01885C103DE8C118481F683643CACC3220DAFCE",
        ),
    ] {
        let mut file = std::fs::File::open(win::root().join("core").join(name))
            .map_err(|_| format!("Не найден core/{name}"))?;
        let mut hash = Sha256::new();
        std::io::copy(&mut file, &mut hash).map_err(|_| "Ошибка чтения ядра")?;
        if format!("{:X}", hash.finalize()) != expected {
            return Err(format!("Проверь версию {name}"));
        }
    }
    Ok(())
}
pub struct Core(pub Child);
impl Drop for Core {
    fn drop(&mut self) {
        let _ = self.0.kill();
        let _ = self.0.wait();
    }
}
pub fn spawn(config: Value, test: bool) -> Res<Core> {
    let dir = win::root().join("core");
    let mut cmd = Command::new(dir.join("xray.exe"));
    cmd.current_dir(dir).arg("run");
    if test {
        cmd.arg("-test");
    }
    let mut child = Core(
        cmd.args(["-format", "json", "-c", "stdin:"])
            .creation_flags(0x08000000)
            .stdin(Stdio::piped())
            .stderr(Stdio::null())
            .stdout(Stdio::null())
            .spawn()
            .map_err(|_| "Не удалось запустить Xray")?,
    );
    child
        .0
        .stdin
        .take()
        .unwrap()
        .write_all(config.to_string().as_bytes())
        .map_err(|_| "Xray отклонил конфигурацию")?;
    Ok(child)
}
pub fn tun(p: &profiles::Profile) -> Value {
    json!({"log":{"loglevel":"warning"},"inbounds":[{"protocol":"tun","port":0,"settings":{"name":"PulseTun","mtu":1500,"gateway":["172.29.91.1/30","fdfe:dcba:9876::1/126"],"dns":["1.1.1.1","1.0.0.1"],"autoSystemRoutingTable":["0.0.0.0/1","128.0.0.0/1","::/1","8000::/1"],"autoOutboundsInterface":"auto","autoSystemWfpBlockLeak":["dns"]}}],"outbounds":[p.outbound]})
}
pub fn validate(cfg: Value) -> Res<()> {
    let mut child = spawn(cfg, true)?;
    for _ in 0..140 {
        if let Ok(Some(exit)) = child.0.try_wait() {
            return if exit.success() {
                Ok(())
            } else {
                Err("Xray отклонил профиль".into())
            };
        }
        sleep(Duration::from_millis(50))
    }
    Err("Тайм-аут Xray".into())
}
pub struct Session {
    pub signal: win::Owned,
    pub worker: win::Owned,
    pub since: Instant,
}
impl Drop for Session {
    fn drop(&mut self) {
        self.signal.signal();
        self.worker.done(5000);
    }
}
pub fn start() -> Res<Session> {
    let net = win::network()?;
    if net.external || net.tun {
        return Err("Сначала отключи другой VPN".into());
    }
    let pid = std::process::id();
    let id = format!(
        "{}-{}",
        pid,
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .unwrap()
            .as_nanos()
    );
    let signal = win::event(&id, true)?;
    let worker = win::elevated(&format!("--worker {pid} {id}"))?;
    let mut s = Session {
        signal,
        worker,
        since: Instant::now(),
    };
    for _ in 0..90 {
        if s.worker.done(200) {
            return Err("VPN не запустился. Проверь профиль и права.".into());
        }
        if win::network()?.tun && !s.worker.done(850) && win::network()?.tun {
            s.since = Instant::now();
            return Ok(s);
        }
    }
    Err("Адаптер VPN не появился".into())
}
pub fn worker(pid: u32, key: &str) -> Res<()> {
    let parent = win::parent(pid)?;
    let stop = win::event(key, false)?;
    let net = win::network()?;
    if net.external || net.tun {
        return Err("Другой VPN".into());
    }
    check()?;
    let s = profiles::load()?;
    let items = profiles::parse(&s.body);
    let cfg = tun(items.get(s.index).ok_or("Нет профиля")?);
    validate(cfg.clone())?;
    if parent.done(0) || stop.done(0) {
        return Ok(());
    }
    let mut core = spawn(cfg, false)?;
    while !parent.done(0) && !stop.done(200) {
        if core.0.try_wait().ok().flatten().is_some() {
            break;
        }
    }
    Ok(())
}
pub fn zap_path(old: bool) -> PathBuf {
    win::desktop().join(if old {
        "zapret-discord-youtube-1.10.4"
    } else {
        "zapret-discord-youtube-2.0.0"
    })
}
pub fn zap_bin(old: bool) -> PathBuf {
    zap_path(old)
        .join("bin")
        .join(if old { "winws.exe" } else { "winws2.exe" })
}
pub fn tg_bin() -> PathBuf {
    win::desktop().join("TgWsProxy_windows.exe")
}
pub fn tg_port() -> u16 {
    std::env::var_os("APPDATA")
        .and_then(|a| std::fs::read(PathBuf::from(a).join(r"TgWsProxy\config.json")).ok())
        .and_then(|b| serde_json::from_slice::<Value>(&b).ok())
        .and_then(|v| {
            v["port"]
                .as_u64()
                .and_then(|x| x.try_into().ok())
                .or_else(|| v["port"].as_str()?.parse().ok())
        })
        .unwrap_or(0)
}
pub fn zap_worker(old: bool, on: bool) -> Res<()> {
    let path = zap_bin(old);
    if on && !win::matching(&path, false) {
        if !path.is_file() || !zap_path(old).join("general.bat").is_file() {
            return Err("Не найден Zapret".into());
        }
        let shell =
            PathBuf::from(std::env::var_os("SystemRoot").unwrap()).join(r"System32\cmd.exe");
        let mut cmd = Command::new(shell)
            .current_dir(zap_path(old))
            .args(["/d", "/c", "general.bat"])
            .env("NO_UPDATE_CHECK", "1")
            .creation_flags(0x08000000)
            .spawn()
            .map_err(|_| "Ошибка Zapret")?;
        for _ in 0..60 {
            sleep(Duration::from_millis(200));
            if win::matching(&path, false) {
                return Ok(());
            }
        }
        let _ = cmd.kill();
        let _ = cmd.wait();
    } else if !on {
        win::matching(&path, true);
    }
    Ok(())
}
pub fn service(zap: bool, old: bool, on: bool) -> Res<()> {
    let p = if zap { zap_bin(old) } else { tg_bin() };
    if on && !p.is_file() {
        return Err("Программа не найдена на рабочем столе".into());
    }
    if win::matching(&p, false) == on {
        return Ok(());
    }
    if zap {
        let helper = win::elevated(&format!("--zap {} {}", old, on))?;
        if !helper.done(20000) {
            return Err("Истекло время запуска Zapret".into());
        }
    } else if on {
        if win::listener(tg_port()).is_some() {
            return Err("Порт TGWSProxy занят".into());
        }
        Command::new(&p)
            .current_dir(win::desktop())
            .creation_flags(0x08000000)
            .spawn()
            .map_err(|_| "Ошибка запуска TGWSProxy")?;
    } else {
        win::matching(&p, true);
    }
    for _ in 0..30 {
        sleep(Duration::from_millis(180));
        if win::matching(&p, false) == on {
            return Ok(());
        }
    }
    Err("Состояние программы не изменилось".into())
}
