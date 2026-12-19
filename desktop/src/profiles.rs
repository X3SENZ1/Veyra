use crate::{win, Res};
use base64::{engine::general_purpose::STANDARD, Engine};
use serde::{Deserialize, Serialize};
use serde_json::{json, Value as V};
use std::io::Read;
use url::Url;
#[derive(Clone, Serialize, Deserialize, Default)]
#[serde(rename_all = "PascalCase")]
pub struct Subscription {
    pub link: String,
    pub body: String,
    pub index: usize,
}
#[derive(Clone, Serialize)]
pub struct Profile {
    pub name: String,
    pub protocol: String,
    pub host: String,
    pub port: u16,
    pub transport: String,
    pub protection: String,
    pub format: String,
    #[serde(skip)]
    pub outbound: V,
}
fn decode(s: &str) -> Option<String> {
    let mut t: String = s.chars().filter(|c| !c.is_whitespace()).collect();
    t = t.replace('-', "+").replace('_', "/");
    while t.len() % 4 != 0 {
        t.push('=')
    }
    String::from_utf8(STANDARD.decode(t).ok()?).ok()
}
fn un(s: &str) -> String {
    percent_encoding::percent_decode_str(s)
        .decode_utf8_lossy()
        .into_owned()
}
fn val(v: &V, k: &str) -> String {
    match &v[k] {
        V::String(s) => s.clone(),
        V::Number(n) => n.to_string(),
        _ => String::new(),
    }
}
fn fallback(s: String, d: &str) -> String {
    if s.is_empty() {
        d.into()
    } else {
        s
    }
}
fn parse_link(line: &str) -> Option<Profile> {
    if line.len() > 65536 {
        return None;
    }
    let (kind, rest) = line.split_once("://")?;
    let (rest, label) = rest.split_once('#').unwrap_or((rest, ""));
    let mut name = un(label);
    if kind == "vmess" && !rest.contains('@') {
        let mut q: V = serde_json::from_str(&decode(rest)?).ok()?;
        if !q.is_object() {
            return None;
        }
        q["type"] = q["net"].clone();
        q["security"] = q["tls"].clone();
        q["serviceName"] = q["path"].clone();
        return build(
            "vmess",
            val(&q, "add"),
            val(&q, "port").parse().ok()?,
            val(&q, "id"),
            &q,
            fallback(val(&q, "ps"), &name),
            false,
        );
    }
    let (main, params) = rest.split_once('?').unwrap_or((rest, ""));
    let mut q = json!({});
    for pair in params.split('&') {
        if let Some((k, v)) = pair.split_once('=') {
            q[un(k)] = V::String(un(v))
        }
    }
    let main = if kind == "ss" && !main.contains('@') {
        decode(main)?
    } else {
        main.to_owned()
    };
    let (auth, addr) = main.rsplit_once('@')?;
    let u = Url::parse(&format!("tcp://{}", addr)).ok()?;
    let mut key = un(auth);
    let mut proto = kind;
    if kind == "ss" {
        if !q["plugin"].is_null() {
            return None;
        }
        if !key.contains(':') {
            key = decode(&key)?
        }
        let (cipher, pass) = key.split_once(':')?;
        q["method"] = json!(cipher);
        key = pass.into();
        proto = "shadowsocks";
    }
    if name.is_empty() {
        name = u.host_str()?.into()
    }
    build(
        proto,
        u.host_str()?.trim_matches(['[', ']']).into(),
        u.port()?,
        key,
        &q,
        name,
        false,
    )
}
fn parse_json(ob: &V, label: String) -> Option<Profile> {
    let proto = ob["protocol"].as_str()?;
    let cfg = &ob["settings"];
    let st = &ob["streamSettings"];
    let uuid = matches!(proto, "vless" | "vmess");
    let ep = if cfg["address"].is_string() {
        cfg
    } else {
        &cfg[if uuid { "vnext" } else { "servers" }][0]
    };
    let user = if ep["users"].is_array() {
        &ep["users"][0]
    } else {
        ep
    };
    let net = val(st, "network");
    let sec = val(st, "security");
    let tls = &st[format!("{sec}Settings")];
    let tr = &st[format!("{net}Settings")];
    let q = json!({"type":net,"security":sec,"sni":tls["serverName"],"fp":tls["fingerprint"],"pbk":fallback(val(tls,"password"),&val(tls,"publicKey")),"sid":tls["shortId"],"spx":tls["spiderX"],"alpn":tls["alpn"],"path":tr["path"],"host":fallback(val(tr,"host"),&val(&tr["headers"],"Host")),"mode":tr["mode"],"serviceName":tr["serviceName"],"authority":tr["authority"],"flow":user["flow"],"encryption":user["encryption"],"method":user["method"],"scy":user["security"],"extra":tr});
    build(
        proto,
        val(ep, "address"),
        val(ep, "port").parse().ok()?,
        val(user, if uuid { "id" } else { "password" }),
        &q,
        label,
        true,
    )
}
fn build(
    proto: &str,
    host: String,
    port: u16,
    key: String,
    q: &V,
    name: String,
    is_json: bool,
) -> Option<Profile> {
    if key.is_empty()
        || port == 0
        || host.is_empty()
        || host.len() > 253
        || host
            .chars()
            .any(|c| c.is_whitespace() || "/@\\?#".contains(c))
    {
        return None;
    }
    let get = |k: &str, d: &str| fallback(val(q, k), d);
    let mut net = get("type", "tcp").to_lowercase();
    if net == "raw" {
        net = "tcp".into()
    }
    if net == "splithttp" {
        net = "xhttp".into()
    }
    let sec = get("security", if proto == "trojan" { "tls" } else { "none" }).to_lowercase();
    let hdr = val(q, "host");
    let path = get("path", "/");
    let sni = get("sni", if hdr.is_empty() { &host } else { &hdr });
    let mut stream = json!({"network":net,"security":sec});
    match sec.as_str() {
        "tls" => {
            let mut tls = json!({"serverName":sni,"fingerprint":get("fp","chrome")});
            if q["alpn"].is_array() {
                tls["alpn"] = q["alpn"].clone()
            } else if !val(q, "alpn").is_empty() {
                tls["alpn"] = json!(val(q, "alpn").split(',').collect::<Vec<_>>())
            }
            stream["tlsSettings"] = tls;
        }
        "reality" => {
            let pk = val(q, "pbk");
            if pk.is_empty() || sni.is_empty() {
                return None;
            }
            stream["realitySettings"] = json!({"serverName":sni,"fingerprint":get("fp","chrome"),"publicKey":pk,"shortId":val(q,"sid"),"spiderX":get("spx","/")});
        }
        "none" => {}
        _ => return None,
    }
    match net.as_str() {
        "tcp" if get("headerType", "none") == "none" => {}
        "ws" | "httpupgrade" => stream[format!("{net}Settings")] = json!({"host":hdr,"path":path}),
        "grpc" => {
            stream["grpcSettings"] = json!({"serviceName":val(q,"serviceName"),"authority":val(q,"authority"),"multiMode":val(q,"mode")=="multi"})
        }
        "xhttp" => {
            let extra = if q["extra"].is_object() {
                q["extra"].clone()
            } else {
                serde_json::from_str::<V>(&val(q, "extra")).unwrap_or(V::Null)
            };
            let mut cfg = json!({"host":hdr,"path":path,"mode":get("mode",&fallback(val(&extra,"mode"),"auto"))});
            // Only allow bounded transport parameters. Never import arbitrary dialers or routing.
            let range = |x: &V| {
                x.as_u64().is_some_and(|n| n <= 1_000_000)
                    || x.as_str().is_some_and(|s| {
                        s.len() < 20
                            && s.split('-').count() <= 2
                            && s.split('-')
                                .all(|w| w.parse::<u32>().is_ok_and(|n| n <= 1_000_000))
                    })
            };
            if range(&extra["xPaddingBytes"]) {
                cfg["xPaddingBytes"] = extra["xPaddingBytes"].clone()
            }
            for k in [
                "maxConcurrency",
                "maxConnections",
                "cMaxReuseTimes",
                "hMaxRequestTimes",
                "hMaxReusableSecs",
                "hKeepAlivePeriod",
            ] {
                if range(&extra["xmux"][k]) {
                    cfg["xmux"][k] = extra["xmux"][k].clone()
                }
            }
            stream["xhttpSettings"] = cfg;
        }
        _ => return None,
    }
    let settings = match proto {
        "vless" | "vmess" => {
            let user = if proto == "vless" {
                json!({"id":key,"flow":val(q,"flow"),"encryption":get("encryption","none")})
            } else {
                json!({"id":key,"security":get("scy","auto")})
            };
            json!({"vnext":[{"address":host,"port":port,"users":[user]}]})
        }
        "trojan" | "shadowsocks" => {
            let mut ep = json!({"address":host,"port":port,"password":key});
            if proto == "shadowsocks" {
                ep["method"] = q["method"].clone()
            }
            json!({"servers":[ep]})
        }
        _ => return None,
    };
    let name: String = name
        .chars()
        .filter(|c| !c.is_control() && !matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}'))
        .take(100)
        .collect();
    Some(Profile {
        name: fallback(name.trim().into(), &host),
        protocol: proto.to_uppercase(),
        host,
        port,
        transport: net.to_uppercase(),
        protection: if sec == "none" {
            String::new()
        } else {
            sec.to_uppercase()
        },
        format: if is_json {
            "JSON".into()
        } else {
            String::new()
        },
        outbound: json!({"protocol":proto,"settings":settings,"streamSettings":stream}),
    })
}
pub fn parse(body: &str) -> Vec<Profile> {
    let s = body.trim().trim_start_matches('\u{feff}');
    let text = if !s.contains("://") && !s.starts_with(['[', '{']) {
        decode(s).unwrap_or_default()
    } else {
        s.into()
    };
    let mut out = vec![];
    if text.trim().starts_with(['[', '{']) {
        if let Ok(doc) = serde_json::from_str::<V>(&text) {
            for obj in doc
                .as_array()
                .map(Vec::as_slice)
                .unwrap_or(std::slice::from_ref(&doc))
            {
                for ob in obj["outbounds"]
                    .as_array()
                    .map(Vec::as_slice)
                    .unwrap_or(std::slice::from_ref(obj))
                {
                    if let Some(p) = parse_json(ob, fallback(val(obj, "remarks"), &val(ob, "tag")))
                    {
                        out.push(p)
                    }
                }
            }
        }
    } else {
        out.extend(text.lines().filter_map(|s| parse_link(s.trim())))
    }
    out
}
pub fn load() -> Res<Subscription> {
    let path = win::data().join("subscription.dat");
    if !path.exists() {
        return Ok(Subscription::default());
    }
    let bytes = std::fs::read(path).map_err(|_| "Не удалось прочитать подписку")?;
    serde_json::from_slice(&win::crypt(bytes, false)?)
        .map_err(|_| "Неверный формат подписки".into())
}
impl Subscription {
    pub fn save(&self) -> Res<()> {
        win::save(
            "subscription.dat",
            &win::crypt(
                serde_json::to_vec(self).map_err(|_| "Ошибка сохранения")?,
                true,
            )?,
        )
    }
}
pub fn fetch(link: String) -> Res<Subscription> {
    let uri = Url::parse(&link).map_err(|_| "Нужна HTTPS-ссылка")?;
    if uri.scheme() != "https" || !uri.username().is_empty() || uri.password().is_some() {
        return Err("Нужна HTTPS-ссылка без логина и пароля".into());
    }
    let client = reqwest::blocking::Client::builder()
        .https_only(true)
        .timeout(std::time::Duration::from_secs(15))
        .user_agent("PulsePanel/1.0 (Windows; Xray)")
        .redirect(reqwest::redirect::Policy::limited(5))
        .build()
        .map_err(|_| "Ошибка HTTPS")?;
    let mut body = String::new();
    client
        .get(uri)
        .send()
        .and_then(|r| r.error_for_status())
        .map_err(|_| "Не удалось обновить подписку")?
        .take(2097153)
        .read_to_string(&mut body)
        .map_err(|_| "Ошибка чтения подписки")?;
    if body.len() > 2097152 {
        return Err("Подписка больше 2 МБ".into());
    }
    Ok(Subscription {
        link,
        body,
        index: 0,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn encoded_list_keeps_order_and_credentials_private() {
        let links="trojan://synthetic-secret@example.org:443#First%20Test\nss://aes-128-gcm:synthetic-secret@example.org:8388#Second";
        let profiles = parse(&STANDARD.encode(links));
        assert_eq!(profiles.len(), 2);
        assert_eq!(profiles[0].name, "First Test");
        assert_eq!(profiles[1].port, 8388);
        assert!(!serde_json::to_string(&profiles)
            .unwrap()
            .contains("synthetic-secret"));
    }

    #[test]
    fn malformed_lines_do_not_interrupt_import() {
        let list=format!("vmess://{}\nunknown://test@example.org:999\nvless://00000000-0000-4000-8000-000000000001@example.org:443?security=tls&type=xhttp",STANDARD.encode("[]"));
        let profiles = parse(&list);
        assert_eq!(profiles.len(), 1);
        assert_eq!(profiles[0].outbound["streamSettings"]["network"], "xhttp");
    }

    #[test]
    fn windows_storage_round_trip() {
        let data = b"synthetic test".to_vec();
        let encrypted = win::crypt(data.clone(), true).unwrap();
        assert_ne!(encrypted, data);
        assert_eq!(win::crypt(encrypted, false).unwrap(), data);
    }
}
