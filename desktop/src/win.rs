use crate::Res;
use std::{
    net::Ipv4Addr,
    os::windows::ffi::OsStrExt,
    path::{Path, PathBuf},
    ptr::*,
};
use windows_sys::Win32::{
    Foundation::*,
    NetworkManagement::IpHelper::*,
    Networking::WinSock::*,
    Security::Cryptography::*,
    Storage::FileSystem::*,
    System::{Diagnostics::ToolHelp::*, Threading::*},
    UI::Shell::*,
};
pub fn data() -> PathBuf {
    PathBuf::from(std::env::var_os("LOCALAPPDATA").unwrap()).join("PulsePanel")
}
pub fn desktop() -> PathBuf {
    unsafe {
        let mut buf = [0u16; 260];
        if SHGetFolderPathW(
            null_mut(),
            CSIDL_DESKTOPDIRECTORY as i32,
            null_mut(),
            0,
            buf.as_mut_ptr(),
        ) == 0
        {
            return PathBuf::from(string(buf.as_ptr()));
        }
        PathBuf::from(std::env::var_os("USERPROFILE").unwrap()).join("Desktop")
    }
}
pub fn root() -> PathBuf {
    let dir = std::env::current_exe()
        .unwrap()
        .parent()
        .unwrap()
        .to_owned();
    #[cfg(debug_assertions)]
    if !dir.join("core").is_dir() {
        return PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .join("../..")
            .canonicalize()
            .unwrap();
    }
    dir
}
fn wide(s: impl AsRef<std::ffi::OsStr>) -> Vec<u16> {
    s.as_ref().encode_wide().chain([0]).collect()
}
unsafe fn string(p: *const u16) -> String {
    if p.is_null() {
        return String::new();
    }
    let mut len = 0;
    while *p.add(len) != 0 {
        len += 1
    }
    String::from_utf16_lossy(std::slice::from_raw_parts(p, len))
}
pub fn crypt(mut bytes: Vec<u8>, protect: bool) -> Res<Vec<u8>> {
    unsafe {
        let input = CRYPT_INTEGER_BLOB {
            cbData: bytes.len() as u32,
            pbData: bytes.as_mut_ptr(),
        };
        let mut out = CRYPT_INTEGER_BLOB::default();
        let ok = if protect {
            CryptProtectData(&input, null(), null(), null_mut(), null(), 1, &mut out)
        } else {
            CryptUnprotectData(&input, null_mut(), null(), null_mut(), null(), 1, &mut out)
        };
        if ok == 0 {
            return Err("Windows не смогла обработать подписку".into());
        }
        let result = std::slice::from_raw_parts(out.pbData, out.cbData as usize).to_vec();
        LocalFree(out.pbData.cast());
        Ok(result)
    }
}
pub fn save(name: &str, bytes: &[u8]) -> Res<()> {
    std::fs::create_dir_all(data()).map_err(|_| "Нет доступа к профилю")?;
    let tmp = data().join(format!("{name}.{}.tmp", std::process::id()));
    std::fs::write(&tmp, bytes).map_err(|_| "Ошибка сохранения")?;
    if unsafe {
        MoveFileExW(
            wide(tmp).as_ptr(),
            wide(data().join(name)).as_ptr(),
            MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH,
        )
    } == 0
    {
        return Err("Файл занят".into());
    }
    Ok(())
}
#[derive(Default, serde::Serialize)]
pub struct Network {
    pub external: bool,
    pub tun: bool,
    pub rx: u64,
    pub tx: u64,
    #[serde(skip)]
    pub direct: Option<(String, String)>,
}
fn vpn(label: &str, t: u32) -> bool {
    if t == 131 {
        return !["teredo", "isatap", "6to4"]
            .iter()
            .any(|k| label.contains(k));
    }
    (t == 23 && !label.contains("pppoe"))
        || [
            "vpn",
            "wintun",
            "wireguard",
            "tap-windows",
            "tap-win32",
            "tailscale",
            "anyconnect",
            "fortissl",
            "globalprotect",
            "nordlynx",
            "lightway",
            "softether",
            "cloudflare warp",
            "tun_",
        ]
        .iter()
        .any(|k| label.contains(k))
}
unsafe fn ip(a: SOCKET_ADDRESS) -> Option<Ipv4Addr> {
    if a.lpSockaddr.is_null() || (*a.lpSockaddr).sa_family != AF_INET {
        return None;
    }
    Some(Ipv4Addr::from(
        (*a.lpSockaddr.cast::<SOCKADDR_IN>())
            .sin_addr
            .S_un
            .S_addr
            .to_ne_bytes(),
    ))
}
pub fn network() -> Res<Network> {
    unsafe {
        let mut n = Network::default();
        let mut size = 16384u32;
        let mut best = u32::MAX;
        loop {
            let mut buf = vec![0u64; size as usize / 8 + 1];
            let mut p = buf.as_mut_ptr().cast::<IP_ADAPTER_ADDRESSES_LH>();
            let status = GetAdaptersAddresses(
                AF_INET as u32,
                GAA_FLAG_INCLUDE_GATEWAYS,
                null(),
                p,
                &mut size,
            );
            if status == ERROR_BUFFER_OVERFLOW {
                continue;
            }
            if status != 0 {
                return Err("Нет данных о сетевых интерфейсах".into());
            }
            while let Some(a) = p.as_ref() {
                p = a.Next;
                if a.OperStatus != 1 || a.IfType == 24 {
                    continue;
                }
                let name = string(a.FriendlyName);
                let label = format!("{} {}", name, string(a.Description)).to_lowercase();
                let mut row = MIB_IF_ROW2 {
                    InterfaceLuid: a.Luid,
                    ..Default::default()
                };
                let valid = GetIfEntry2(&mut row) == 0;
                if name.eq_ignore_ascii_case("PulseTun") {
                    n.tun = true;
                    n.rx = row.InOctets;
                    n.tx = row.OutOctets;
                    continue;
                }
                if vpn(&label, a.IfType) {
                    n.external = true;
                    continue;
                }
                if !valid
                    || row.InterfaceAndOperStatusFlags._bitfield & 1 == 0
                    || !matches!(a.IfType, 6 | 71 | 117 | 243 | 244)
                    || a.Ipv4Metric >= best
                {
                    continue;
                }
                if a.FirstGatewayAddress
                    .as_ref()
                    .and_then(|g| ip(g.Address))
                    .is_none_or(|v| v.is_unspecified())
                {
                    continue;
                }
                let mut u = a.FirstUnicastAddress;
                while let Some(addr) = u.as_ref() {
                    if let Some(v) = ip(addr.Address)
                        .filter(|v| !v.is_link_local() && !v.is_unspecified() && !v.is_loopback())
                    {
                        best = a.Ipv4Metric;
                        n.direct = Some((name, v.to_string()));
                        break;
                    }
                    u = addr.Next;
                }
            }
            return Ok(n);
        }
    }
}
pub struct Owned(pub HANDLE);
unsafe impl Send for Owned {}
impl Drop for Owned {
    fn drop(&mut self) {
        unsafe {
            CloseHandle(self.0);
        }
    }
}
impl Owned {
    pub fn done(&self, ms: u32) -> bool {
        unsafe { WaitForSingleObject(self.0, ms) == 0 }
    }
    pub fn signal(&self) {
        unsafe {
            SetEvent(self.0);
        }
    }
}
pub fn event(name: &str, create: bool) -> Res<Owned> {
    unsafe {
        let name = wide(format!(r"Local\Veyra-{}", name));
        let h = if create {
            CreateEventW(null(), 1, 0, name.as_ptr())
        } else {
            OpenEventW(SYNCHRONIZE, 0, name.as_ptr())
        };
        if h.is_null() {
            Err("Нет сигнала управления VPN".into())
        } else {
            Ok(Owned(h))
        }
    }
}
pub fn elevated(args: &str) -> Res<Owned> {
    unsafe {
        let exe = wide(std::env::current_exe().unwrap());
        let verb = wide("runas");
        let params = wide(args);
        let mut info = SHELLEXECUTEINFOW {
            cbSize: std::mem::size_of::<SHELLEXECUTEINFOW>() as _,
            fMask: SEE_MASK_NOCLOSEPROCESS,
            lpVerb: verb.as_ptr(),
            lpFile: exe.as_ptr(),
            lpParameters: params.as_ptr(),
            nShow: 0,
            ..Default::default()
        };
        if ShellExecuteExW(&mut info) == 0 || info.hProcess.is_null() {
            Err("Не удалось получить права администратора".into())
        } else {
            Ok(Owned(info.hProcess))
        }
    }
}
pub fn matching(path: &Path, kill: bool) -> bool {
    unsafe {
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if snap == INVALID_HANDLE_VALUE {
            return false;
        }
        let _guard = Owned(snap);
        let mut e = PROCESSENTRY32W {
            dwSize: std::mem::size_of::<PROCESSENTRY32W>() as _,
            ..Default::default()
        };
        let mut more = Process32FirstW(snap, &mut e);
        let mut found = false;
        while more != 0 {
            if string(e.szExeFile.as_ptr())
                .eq_ignore_ascii_case(&path.file_name().unwrap().to_string_lossy())
            {
                let h = OpenProcess(
                    PROCESS_QUERY_LIMITED_INFORMATION | if kill { PROCESS_TERMINATE } else { 0 },
                    0,
                    e.th32ProcessID,
                );
                if !h.is_null() {
                    let _g = Owned(h);
                    let mut b = [0u16; 2048];
                    let mut len = b.len() as u32;
                    if QueryFullProcessImageNameW(h, 0, b.as_mut_ptr(), &mut len) != 0
                        && String::from_utf16_lossy(&b[..len as usize]).to_lowercase()
                            == path.to_string_lossy().to_lowercase()
                    {
                        found = true;
                        if kill {
                            TerminateProcess(h, 0);
                        }
                    }
                }
            }
            more = Process32NextW(snap, &mut e);
        }
        found
    }
}
pub fn parent(pid: u32) -> Res<Owned> {
    unsafe {
        let h = OpenProcess(PROCESS_SYNCHRONIZE, 0, pid);
        if h.is_null() {
            Err("Процесс закрыт".into())
        } else {
            Ok(Owned(h))
        }
    }
}
pub fn listener(port: u16) -> Option<u32> {
    unsafe {
        let mut size = 0;
        GetExtendedTcpTable(
            null_mut(),
            &mut size,
            0,
            AF_INET as u32,
            TCP_TABLE_OWNER_PID_LISTENER,
            0,
        );
        let mut buf = vec![0u32; size as usize / 4 + 100];
        size = buf.len() as u32 * 4;
        if GetExtendedTcpTable(
            buf.as_mut_ptr().cast(),
            &mut size,
            0,
            AF_INET as u32,
            TCP_TABLE_OWNER_PID_LISTENER,
            0,
        ) != 0
        {
            return None;
        }
        buf[1..]
            .chunks_exact(6)
            .take(buf[0] as usize)
            .find(|r| u16::from_be(r[2] as u16) == port)
            .map(|r| r[5])
    }
}
