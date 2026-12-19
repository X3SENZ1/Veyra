use sha2::{Digest, Sha256};
use std::{
    env, fs,
    path::{Path, PathBuf},
};
fn record(base: &Path, dir: &Path, rows: &mut Vec<String>) {
    for e in fs::read_dir(dir).unwrap() {
        let path = e.unwrap().path();
        assert!(!path.is_symlink());
        if path.is_dir() {
            record(base, &path, rows);
            continue;
        }
        let hash = Sha256::digest(fs::read(&path).unwrap());
        let name = path
            .strip_prefix(base)
            .unwrap()
            .to_str()
            .unwrap()
            .replace('\\', "/");
        rows.push(format!("({name:?},\"{hash:x}\"),"));
    }
}
fn main() {
    println!("cargo:rerun-if-env-changed=VEYRA_NETWORK_DIR");
    let mut rows = Vec::new();
    if let Some(dir) = env::var_os("VEYRA_NETWORK_DIR") {
        let path = PathBuf::from(dir);
        assert!(path.join("VeyraNetwork.exe").is_file());
        println!("cargo:rerun-if-changed={}", path.display());
        record(&path, &path, &mut rows);
        rows.sort();
    }
    fs::write(
        PathBuf::from(env::var_os("OUT_DIR").unwrap()).join("network.rs"),
        format!("&[{}]", rows.join("\n")),
    )
    .unwrap();
    tauri_build::build()
}
