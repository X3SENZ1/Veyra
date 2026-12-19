"""Build the Veyra network module with Cygwin x64 GCC and Lua 5.3."""
from pathlib import Path
import json,shutil,sys,re,subprocess,os
src,assets,build,out,cyg=map(lambda p:Path(p).resolve(),sys.argv[1:])
os.environ["PATH"]=str(cyg/"bin")+os.pathsep+os.environ["PATH"]
shutil.copytree(src/"nfq2",build,dirs_exist_ok=True)
shutil.copyfile(Path(__file__).with_name("network.c"),build/"veyra.c")
names=Path(__file__).with_name("profiles.txt").read_text().splitlines()
os.chdir(build)
nf=Path("nfqws.c")
code=nf.read_text()
assert code.count("int main(int argc, char **argv)")==1
code=code.replace("int main(int argc, char **argv)","int zapret_main(int argc, char **argv)")
mark="if (!params.intercept)"
pos=code.index(mark,code.index("if (!win_sandbox())"))
nf.write_text(code[:pos]+"extern void veyra_ready(void); veyra_ready();\n\t\t"+code[pos:])
def load(name):
    file=assets/("general.bat" if name=="General" else f"general ({name}).bat")
    bat=file.read_text(encoding="utf-8-sig").split('winws2.exe"',1)[1]
    for key,val in dict(BIN="bin/",LUA="lua/",LISTS="lists/",GameFilterTCP="12",GameFilterUDP="12",YoutubeWSOptions="",YoutubeWSProfile="").items():
        bat=bat.replace("%"+key+"%",val)
    args=re.findall(r'(?:[^\s"]|"[^"]*")+',bat.replace("^",""))
    if re.search(r"%\w+%",bat) or not args or not all(x.startswith("--") for x in args):
        raise ValueError(f"Unknown syntax in {file.name}")
    return [x.replace('"','') for x in args]

profiles=[load(name) for name in names]
rows=[",\n".join(map(json.dumps,args)) for args in profiles]
Path("general.h").write_text(
    f"static const char *profiles[][{max(map(len,profiles))+1}]={{\n"+
    ",\n".join("{"+row+"}" for row in rows)+"};\n")
out.mkdir(parents=True,exist_ok=True)
for folder,ext in [('bin','*.bin'),('lua','*.lua'),('lists','*.txt')]:
    (out/folder).mkdir(exist_ok=True)
    for f in (assets/folder).glob(ext):
        if not f.name.endswith("-user.txt"):
            shutil.copyfile(f,out/folder/f.name)
for name,default in {"ipset-exclude-user.txt":"203.0.113.113/32","list-general-user.txt":"domain.example.abc","list-exclude-user.txt":"domain.example.abc"}.items():
    path=out/"lists"/name
    if not path.exists():
        path.write_text(default+"\n")
shutil.copyfile(assets/"LICENSE.txt",out/"Flowseal-LICENSE.txt")
shutil.copyfile(src/"docs/LICENSE.txt",out/"Zapret-LICENSE.txt")
for f in ["WinDivert.dll","WinDivert64.sys"]:
    shutil.copyfile(assets/"bin"/f,out/f)
for f in ["cygwin1.dll","cyglua-5.3.dll","cygz.dll","cyggcc_s-seh-1.dll"]:
    shutil.copyfile(cyg/"bin"/f,out/f)
files=[str(p).replace("\\","/") for pat in ("*.c","crypto/*.c") for p in Path(".").glob(pat)]
subprocess.run(["gcc","-s","-O2","-std=gnu99","-Wno-address-of-packed-member","-DHAS_LUAPOSIX=0","-DHAS_LINENOISE=0","-I/usr/include/lua5.3","-Iwindows","-o","VeyraNetwork.exe",*files,"-Lwindows/windivert","-llua5.3","-lz","-lole32","-loleaut32","-liphlpapi","-lntdll","-lwindivert64"],check=True)
shutil.copyfile("VeyraNetwork.exe",out/"VeyraNetwork.exe")
