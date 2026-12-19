use crate::{engine, profiles::Profile, win, Res};
use serde_json::{json, Value};
use std::{
    io::{Read, Write},
    net::{TcpListener, TcpStream},
    sync::{
        atomic::{AtomicBool, AtomicUsize, Ordering::*},
        Arc,
    },
    thread,
    time::{Duration, Instant},
};
#[derive(Clone, Default, serde::Serialize)]
pub struct Reading {
    pub first: Option<u64>,
    pub samples: Vec<u64>,
    pub median: Option<u64>,
    pub reason: String,
}
impl Reading {
    fn finish(&mut self) {
        let mut sorted = self.samples.clone();
        sorted.sort_unstable();
        self.median = match sorted.as_slice() {
            [_, m, _] => Some(*m),
            [a, b] => Some((a + b).div_ceil(2)),
            _ => None,
        }
    }
}
fn measure(port: u16, cancel: &AtomicBool) -> Reading {
    let mut value = Reading::default();
    let mut perform = || -> Res<()> {
        let mut tcp =
            TcpStream::connect_timeout(&([127, 0, 0, 1], port).into(), Duration::from_secs(1))
                .map_err(|_| "Нет локального соединения")?;
        let _ = tcp.set_nodelay(true);
        let _ = tcp.set_write_timeout(Some(Duration::from_secs(1)));
        for i in 0..4 {
            if i != 0 {
                thread::sleep(Duration::from_millis(60))
            }
            if cancel.load(Relaxed) {
                return Err("Отменено".into());
            }
            let start = Instant::now();
            let limit = Duration::from_millis(if i == 0 { 15000 } else { 3500 });
            tcp.write_all(b"GET /generate_204 HTTP/1.1\r\nHost: www.gstatic.com\r\nCache-Control: no-cache\r\nConnection: keep-alive\r\n\r\n").map_err(|_|"Соединение прервано")?;
            let mut header = Vec::with_capacity(512);
            loop {
                if cancel.load(Relaxed) {
                    return Err("Отменено".into());
                }
                let left = limit
                    .checked_sub(start.elapsed())
                    .ok_or("Истекло время ожидания")?;
                let _ = tcp.set_read_timeout(Some(
                    left.min(Duration::from_millis(250))
                        .max(Duration::from_millis(1)),
                ));
                let mut buf = [0; 1024];
                match tcp.read(&mut buf) {
                    Ok(0) => return Err("Маршрут закрыл соединение".into()),
                    Ok(n) => header.extend_from_slice(&buf[..n]),
                    Err(e)
                        if matches!(
                            e.kind(),
                            std::io::ErrorKind::TimedOut | std::io::ErrorKind::WouldBlock
                        ) =>
                    {
                        continue
                    }
                    Err(_) => return Err("Соединение прервано".into()),
                }
                if header.len() > 16384 {
                    return Err("Слишком длинный ответ".into());
                }
                if header.ends_with(b"\r\n\r\n") {
                    break;
                }
            }
            if !header.starts_with(b"HTTP/1.1 204 ") {
                return Err("Контрольный сайт не вернул HTTP 204".into());
            }
            let ms = start.elapsed().as_micros().div_ceil(1000).max(1) as u64;
            if i == 0 {
                value.first = Some(ms)
            } else {
                value.samples.push(ms)
            }
        }
        Ok(())
    };
    if let Err(e) = perform() {
        value.reason = e
    }
    value.finish();
    value
}
fn config(batch: &[Profile], ports: &[u16], link: &(String, String)) -> Value {
    let (mut inputs, mut outputs, mut rules) = (vec![], vec![], vec![]);
    for (i, p) in batch.iter().enumerate() {
        let src = format!("in{i}");
        let dst = format!("out{i}");
        inputs.push(json!({"tag":src,"listen":"127.0.0.1","port":ports[i],"protocol":"dokodemo-door","settings":{"address":"www.gstatic.com","port":80,"network":"tcp"}}));
        let mut out = p.outbound.clone();
        out["tag"] = json!(dst);
        out["streamSettings"]["sockopt"] = json!({"interface":link.0,"domainStrategy":"UseIPv4"});
        out["sendThrough"] = json!(link.1);
        outputs.push(out);
        rules.push(json!({"type":"field","inboundTag":[src],"outboundTag":dst}));
    }
    json!({"log":{"loglevel":"none"},"inbounds":inputs,"outbounds":outputs,"routing":{"rules":rules}})
}
pub fn run(
    items: Vec<(usize, Profile)>,
    cancel: Arc<AtomicBool>,
    report: impl Fn(usize, Reading) + Sync,
) -> Res<()> {
    let link = win::network()?
        .direct
        .ok_or("Нет прямого подключения Wi-Fi или Ethernet. Проверка остановлена.")?;
    engine::check()?;
    for chunk in items.chunks(64) {
        if cancel.load(Relaxed) {
            break;
        }
        let batch: Vec<_> = chunk.iter().map(|(_, p)| p.clone()).collect();
        let mut held = vec![];
        let mut ports = vec![];
        for _ in chunk {
            let listener =
                TcpListener::bind("127.0.0.1:0").map_err(|_| "Ошибка локального порта")?;
            ports.push(listener.local_addr().map_err(|_| "Ошибка порта")?.port());
            held.push(listener);
        }
        let cfg = config(&batch, &ports, &link);
        drop(held);
        let mut core = engine::spawn(cfg, false)?;
        let pid = core.0.id();
        let wait = Instant::now();
        while win::listener(*ports.last().unwrap()) != Some(pid) {
            if cancel.load(Relaxed) {
                return Ok(());
            }
            if wait.elapsed() > Duration::from_secs(5) || core.0.try_wait().ok().flatten().is_some()
            {
                return Err("Xray не запустил проверку. Проверь профили.".into());
            }
            thread::sleep(Duration::from_millis(45))
        }
        let next = AtomicUsize::new(0);
        thread::scope(|s| {
            for _ in 0..8.min(chunk.len()) {
                s.spawn(|| {
                    while !cancel.load(Relaxed) {
                        let i = next.fetch_add(1, Relaxed);
                        if i >= chunk.len() {
                            break;
                        }
                        let result = if win::listener(ports[i]) == Some(pid) {
                            measure(ports[i], &cancel)
                        } else {
                            Reading {
                                reason: "Проверка остановлена".into(),
                                ..Default::default()
                            }
                        };
                        if !cancel.load(Relaxed) {
                            report(chunk[i].0, result)
                        }
                    }
                });
            }
        });
    }
    Ok(())
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn median() {
        let mut r = Reading {
            first: Some(1500),
            samples: vec![90, 800, 61],
            ..Default::default()
        };
        r.finish();
        assert_eq!(r.median, Some(90));
        r.samples.pop();
        r.finish();
        assert_eq!(r.median, Some(445));
        r.samples.pop();
        r.finish();
        assert!(r.median.is_none())
    }
    #[test]
    fn isolated() {
        let p = crate::profiles::parse("trojan://demo@example.org:443#First");
        let c = config(&p, &[51001], &("wifi".into(), "192.0.2.1".into()));
        assert_eq!(
            c["outbounds"][0]["streamSettings"]["sockopt"]["interface"],
            "wifi"
        );
        assert!(engine::tun(&p[0])["outbounds"][0]["sendThrough"].is_null());
        assert_eq!(c["inbounds"][0]["listen"], "127.0.0.1")
    }
}
