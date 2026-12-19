type Profile = {
  name: string;
  host: string;
  port: number;
  format: string;
  transport: string;
  protection: string;
  protocol: string;
};
type Snapshot = {
  zapProfiles: string[];
  items: Profile[];
  selected: number;
  options: string;
  saved: boolean;
  draft: boolean;
  error: string;
};
type Reading = {
  first: number | null;
  samples: number[];
  median: number | null;
  reason: string;
};
type Live = {
  zapActive?: number | null;
  seconds: number | null;
  network: { tun: boolean; external: boolean; rx: number; tx: number };
  zap: boolean;
  tg: boolean;
  ready: boolean;
  port: number;
  direct: string | null;
};
type Prefs = {
  zapProfile: number;
  theme: number;
  hex: string;
  shape: number;
  rate: number;
  tray: boolean;
  speed: boolean;
  graphs: boolean;
  motion: boolean;
  mouse: boolean;
};
const bridge = (window as any).__TAURI__,
  api = <T = Snapshot>(op: string, arg: unknown = null): Promise<T> =>
    bridge.core.invoke("api", { op, arg }),
  win = (action: string) => bridge.core.invoke("window_op", { action });
const $ = <T extends HTMLElement = HTMLElement>(id: string) =>
    document.getElementById(id) as T,
  btn = (id: string) => $<HTMLButtonElement>(id),
  input = (id: string) => $<HTMLInputElement>(id),
  text = (id: string, value: string) => ($(id).textContent = value);
const click = (id: string, fn: () => unknown) => ($(id).onclick = () => fn());
const esc = (v: string) =>
  v
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
const icons: Record<string, string> = {
  power: "M12 2V12 M6 5A9 9 0 1 0 18 5",
  zap: "M14 1L2 14H10L8 23 22 9H13Z",
  tg: "M2 10L22 2 18 22 11 16 7 19 7 13Z M7 13L17 7 11 16",
  card: "M5 4H19Q22 4 22 7V17Q22 20 19 20H5Q2 20 2 17V7Q2 4 5 4Z M2 9H22",
  right: "M2 12H22M14 4L22 12 14 20",
  time: "M12 2A10 10 0 1 0 12.01 2 M12 6V12L17 15",
  down: "M12 3V21M5 14L12 21 19 14",
  up: "M12 21V3M5 10L12 3 19 10",
  search: "M10 2A8 8 0 1 0 10.01 2 M16 16L22 22",
  general:
    "M2 7H7M13 7H22M10 4A3 3 0 1 0 10.01 4M2 17H12M18 17H22M15 14A3 3 0 1 0 15.01 14",
  look: "M12 2A10 10 0 0 0 12 22Q14 22 13 19T16 15H19Q23 15 22 10A10 10 0 0 0 12 2M7 10H8M11 7H12M16 8H17",
  net: "M12 2L22 6V11Q21 19 12 22Q3 19 2 11V6Z M8 12L11 15 17 9",
  info: "M12 2A10 10 0 1 0 12.01 2M12 11V17M12 7V7.2",
};
const icon = (key: string) =>
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="' +
  icons[key] +
  '"/></svg>';
document
  .querySelectorAll<HTMLElement>("[data-icon]")
  .forEach((i) => (i.innerHTML = icon(i.dataset.icon!)));
const cloud = particles($<HTMLCanvasElement>("cloud"));
const countries = [
  "FI финлянд finland helsinki хельсинки",
  "BY беларус belarus минск minsk",
  "FR франц france paris париж",
  "NL нидерланд голланд netherlands holland amsterdam амстердам",
  "DE герман germany frankfurt berlin берлин франкфурт",
  "PL польша poland warsaw варшав",
  "RU россия russia москва moscow",
  "UA украин ukraine",
  "EE эстони estonia",
  "LT литв lithuania",
  "LV латви latvia",
  "AT австри austria vienna вена",
  "BE бельги belgium",
  "IT итали italy milan милан",
  "ES испани spain madrid мадрид",
  "SE швеци sweden stockholm стокгольм",
  "DK дани denmark",
  "NO норвеги norway",
  "CH швейцар switzerland zurich цюрих",
  "CZ чехи czech prague прага",
  "RO румыни romania",
  "BG болгари bulgaria",
  "HU венгри hungary",
  "IE ирланди ireland",
  "AM армени armenia",
  "LU люксембург luxembourg",
  "JP япони japan tokyo токио",
  "US сша usa америка america states",
  "GB великобрит британ англи london лондон kingdom uk",
  "TR турци turkey türkiye",
  "AE оаэ дубай dubai emirates",
  "ID индонези indonesia",
  "GE грузи georgia",
  "CA канад canada",
].map((s) => s.toLowerCase().split(" "));
const emoji = /[\u{1F1E6}-\u{1F1FF}]{2}/u;
function flag(name: string) {
  const e = emoji.exec(name)?.[0],
    words = name.toLowerCase().split(/[^\p{L}]+/u);
  const code = e
    ? Array.from(e, (c) =>
        String.fromCharCode(c.codePointAt(0)! - 127397),
      ).join("")
    : countries
        .find((row) =>
          words.some((w) =>
            row.some((k) => (k.length === 2 ? k === w : w.startsWith(k))),
          ),
        )?.[0]
        .toUpperCase();
  let out = '<svg viewBox="0 0 24 16">';
  const white = "FFFFFF",
    red = "E12739",
    blue = "17469E",
    gold = "FFCA27",
    green = "139559",
    black = "10131B";
  const box = (c: string, x: number, y: number, w: number, h: number) =>
    (out +=
      '<rect fill="#' +
      c +
      '" x="' +
      x +
      '" y="' +
      y +
      '" width="' +
      w +
      '" height="' +
      h +
      '"/>');
  const path = (c: string, d: string) =>
    (out += '<path fill="#' + c + '" d="' + d + '"/>');
  const circle = (c: string, x: number, y: number, r: number) =>
    (out +=
      '<circle fill="#' +
      c +
      '" cx="' +
      x +
      '" cy="' +
      y +
      '" r="' +
      r +
      '"/>');
  const horizontal = (a: string, b: string, c: string) => {
    box(a, 0, 0, 24, 16);
    box(b, 0, 5.33, 24, 5.34);
    box(c, 0, 10.67, 24, 5.33);
  };
  const vertical = (a: string, b: string, c: string) => {
    box(a, 0, 0, 24, 16);
    box(b, 8, 0, 8, 16);
    box(c, 16, 0, 8, 16);
  };
  const cross = (a: string, b: string) => {
    box(a, 0, 0, 24, 16);
    box(b, 7, 0, 3.5, 16);
    box(b, 0, 6.25, 24, 3.5);
  };
  const half = (a: string, b: string) => {
    box(a, 0, 0, 24, 16);
    box(b, 0, 8, 24, 8);
  };
  switch (code) {
    case "FI":
      cross(white, blue);
      break;
    case "DE":
      horizontal(black, red, gold);
      break;
    case "PL":
      half(white, "E41B48");
      break;
    case "FR":
      vertical("153C93", white, red);
      break;
    case "NL":
      horizontal("B82237", white, blue);
      break;
    case "BY":
      box("CF1736", 0, 0, 24, 16);
      box("008948", 0, 10.6, 24, 5.4);
      box(white, 0, 0, 3, 16);
      for (let i = 0; i < 8; i++) box(red, (i % 2) * 1.5, i * 2, 1.5, 1.6);
      break;
    case "RU":
      horizontal(white, blue, red);
      break;
    case "UA":
      half("0275CB", gold);
      break;
    case "EE":
      horizontal("458CD9", black, white);
      break;
    case "LT":
      horizontal(gold, green, red);
      break;
    case "LV":
      box("9B2038", 0, 0, 24, 16);
      box(white, 0, 6.4, 24, 3.2);
      break;
    case "AT":
      horizontal(red, white, red);
      break;
    case "BE":
      vertical(black, gold, red);
      break;
    case "IT":
      vertical(green, white, red);
      break;
    case "ES":
      box(red, 0, 0, 24, 16);
      box(gold, 0, 4, 24, 8);
      box("AA4324", 6, 7, 2, 3);
      break;
    case "SE":
      cross("006AA7", gold);
      break;
    case "DK":
      cross(red, white);
      break;
    case "NO":
      cross(red, white);
      box(blue, 8, 0, 1.5, 16);
      box(blue, 0, 7.25, 24, 1.5);
      break;
    case "CH":
      box(red, 0, 0, 24, 16);
      box(white, 10, 2, 4, 12);
      box(white, 6, 6, 12, 4);
      break;
    case "CZ":
      half(white, red);
      path(blue, "M0,0 L12,8 0,16 Z");
      break;
    case "RO":
      vertical(blue, gold, red);
      break;
    case "BG":
      horizontal(white, green, red);
      break;
    case "HU":
      horizontal(red, white, green);
      break;
    case "IE":
      vertical(green, white, "FF8832");
      break;
    case "AM":
      horizontal(red, blue, "FFA82D");
      break;
    case "LU":
      horizontal(red, white, "39BAEE");
      break;
    case "JP":
      box(white, 0, 0, 24, 16);
      circle(red, 12, 8, 5);
      break;
    case "US":
      box(white, 0, 0, 24, 16);
      for (let i = 0; i < 13; i += 2)
        box(red, 0, (i * 16.0) / 13, 24, 16.0 / 13);
      box("233C89", 0, 0, 11, 8.6);
      for (let i = 0; i < 15; i++)
        box(white, 1 + 2 * (i % 5), 1 + 2.6 * (i / 5), 1, 1);
      break;
    case "GB":
      box(blue, 0, 0, 24, 16);
      path(white, "M0 0H3L24 14V16H21L0 2Z M24 0H21L0 14V16H3L24 2Z");
      box(white, 9, 0, 6, 16);
      box(white, 0, 5, 24, 6);
      box(red, 10.4, 0, 3.2, 16);
      box(red, 0, 6.4, 24, 3.2);
      break;
    case "TR":
      box(red, 0, 0, 24, 16);
      circle(white, 9, 8, 5);
      circle(red, 10.5, 8, 4);
      path(
        white,
        "M16,5 L17,7 19,7 17.5,8.5 18,11 16,9.5 14,11 15,8.5 13,7 15,7Z",
      );
      break;
    case "AE":
      horizontal(green, white, black);
      box(red, 0, 0, 6, 16);
      break;
    case "ID":
      half(red, white);
      break;
    case "GE":
      cross(white, red);
      box(white, 7, 0, 3.5, 16);
      box(red, 10, 0, 4, 16);
      box(red, 0, 6, 24, 4);
      for (const i of [5, 19])
        for (const j of [3, 13]) {
          box(red, i - 1.5, j - 0.5, 3, 1);
          box(red, i - 0.5, j - 1.5, 1, 3);
        }
      break;
    case "CA":
      box(white, 0, 0, 24, 16);
      box(red, 0, 0, 5, 16);
      box(red, 19, 0, 5, 16);
      path(red, "M12,2 L14,7 17,6 16,9 13,11 12,14 11,11 8,9 7,6 10,7Z");
      break;

    default:
      out +=
        '<g stroke="currentColor" fill="none"><circle cx="12" cy="8" r="7"/><ellipse cx="12" cy="8" rx="3" ry="7"/><path d="M5 8H19"/></g>';
  }
  return out + "</svg>";
}
const palettes = [
  "0D0D0F 121315 191B1E 232529 2B2F33 D8EAFF ABB7C5 41464C 68737D FF6331 356DFF",
  "F5F7FB FFFFFF EBEFF7 E3EAF6 D9E5FA 172232 485A74 CAD3E1 798AA5 174DA1 285EE2",
  "08141F 0D2334 0A1D2D 133349 164058 E1F7FF A2C0D4 28485E 587B95 53E7C8 37BCD8",
  "171222 231C33 1F182E 342646 403058 F6EDFF C0ADDB 4B3A66 806D9F D5AAFF AF72FF",
].map((x) => x.split(" "));
function parsePrefs(s: string): Prefs {
  const a = s.split(" "),
    m = s.match(/look=([0-3])\.(auto|[a-fA-F0-9]{6})\.([0-3])\.([0-2])/);
  return {
    zapProfile: Number(s.match(/(?:^| )zap-(\d+)(?: |$)/)?.[1] ?? 0),
    theme: +(m?.[1] ?? 0),
    hex: m && m[2] != "auto" ? m[2] : "",
    shape: +(m?.[3] ?? 0),
    rate: +(m?.[4] ?? 1),
    tray: !a.includes("quit"),
    speed: !a.includes("total"),
    graphs: !a.includes("no-graphs"),
    motion: !a.includes("no-motion"),
    mouse: !a.includes("passive"),
  };
}
function encode(p: Prefs) {
  return (
    [
      p.tray ? "tray" : "quit",
      p.speed ? "speed" : "total",
      p.graphs ? "graphs" : "no-graphs",
      "2.0.0",
      "zap-" + p.zapProfile,
      p.motion ? "motion" : "no-motion",
      "look=" + [p.theme, p.hex || "auto", p.shape, p.rate].join("."),
    ].join(" ") + (p.mouse ? "" : " passive")
  );
}
let model: Snapshot = {
    items: [],
    selected: 0,
    saved: false,
    draft: false,
    error: "",
    options: "",
    zapProfiles: ["General"],
  },
  prefs = parsePrefs(""),
  edit = { ...prefs },
  tab = 0,
  servers = false,
  selected = 0,
  busy = false,
  running = false,
  sequence = 0,
  live: Live = {
    seconds: null,
    network: { external: false, tun: false, rx: 0, tx: 0 },
    zap: false,
    tg: false,
    ready: false,
    port: 0,
    direct: null,
  };
const readings = new Map<number, Reading>(),
  settings = $<HTMLDialogElement>("settings"),
  popup = $<HTMLDialogElement>("popup");
function color(hex: string, light: boolean) {
  const rgb = [0, 2, 4].map((i) => parseInt(hex.slice(i, i + 2), 16)),
    lum = rgb[0] * 0.3 + rgb[1] * 0.59 + rgb[2] * 0.11;
  const amount = light
    ? Math.min(1, 114 / (lum || 1))
    : Math.min(1, 129 / (255 - lum || 1));
  return rgb
    .map((c) =>
      Math.round(light ? c * amount : 255 - (255 - c) * amount)
        .toString(16)
        .padStart(2, "0"),
    )
    .join("");
}
function showMotion() {
  cloud.show(settings.open ? tab === 1 : !servers);
}
function theme(p: Prefs) {
  const cols = [...palettes[p.theme]];
  if (p.hex) cols[9] = cols[10] = color(p.hex, p.theme === 1);
  "base panel side hover selected ink muted line edge accent art"
    .split(" ")
    .forEach((k, i) =>
      document.documentElement.style.setProperty("--" + k, "#" + cols[i]),
    );
  document.documentElement.style.colorScheme = p.theme === 1 ? "light" : "dark";
  document.body.classList.toggle("still", !p.motion);
  cloud.configure(cols[0], cols[10], p.shape, p.rate, p.motion, p.mouse);
  showMotion();
}
let toastId = 0;
function notify(s: string) {
  text("toast", s);
  $("toast").showPopover();
  clearTimeout(toastId);
  toastId = window.setTimeout(() => $("toast").hidePopover(), 4300);
}
function ask(title: string, details: string, exit = false) {
  text("caption", title);
  text("description", details);
  $("confirm").hidden = !exit;
  popup.showModal();
}
click("back", () => popup.close());
click("confirm", () => win("confirm"));
function lock() {
  const vpn = live.seconds !== null;
  for (const id of [
    "vpn",
    "zap",
    "tg",
    "prefs",
    "homeTab",
    "serversTab",
    "edit",
    "server",
    "save",
    "quit",
  ])
    btn(id).disabled = busy;
  btn("apply").disabled = busy || vpn || selected < 0 || !model.items[selected];
  btn("refresh").disabled =
    busy ||
    vpn ||
    running ||
    !model.saved ||
    model.draft ||
    !!input("url").value;
  btn("ping").disabled = busy || !model.items.length;
  btn("fetch").disabled =
    btn("paste").disabled =
    input("url").disabled =
      busy || vpn;
  text("ping", running ? "Остановить" : "Проверить пинг");
}
async function task(f: () => Promise<void>) {
  if (busy) return;
  busy = true;
  lock();
  try {
    await f();
  } catch (e) {
    notify(String(e));
  } finally {
    busy = false;
    lock();
  }
}
function rowName(p: Profile) {
  return p.name.replace(emoji, "").trim() || p.name;
}
function summary() {
  text("count", model.items.length ? "[" + model.items.length + "]" : "");
  const p = model.items[model.selected];
  text("selected", p ? rowName(p) : "Выбрать сервер");
  $("homeFlag").innerHTML = flag(p?.name || "");
  text("protocol", p?.protocol || "");
  $("protocol").hidden = !p;
  text("number", "Серверов — " + model.items.length);
  text(
    "action",
    live.seconds !== null
      ? "Отключить"
      : p
        ? "Подключить"
        : "Добавить подписку",
  );
}
let lastTime = 0,
  rx = 0,
  tx = 0,
  polling = false,
  vpnBusy = false;
const hist = [[] as number[], [] as number[]];
function size(value: number, rate: boolean) {
  let k = 0;
  while (value >= 1024 && k < 4) {
    k++;
    value /= 1024;
  }
  return (
    value.toFixed(k && value < 10 ? 1 : 0) +
    " " +
    ["Б", "КБ", "МБ", "ГБ", "ТБ"][k] +
    (rate ? "/с" : "")
  );
}
function display() {
  const n = live.network,
    secs = live.seconds ?? 0,
    up = n.tun && live.seconds !== null;
  $("status").innerHTML = vpnBusy
    ? up
      ? "Отключение…"
      : "Подключение…"
    : "<span>VPN</span> " +
      (up ? "подключён" : live.seconds !== null ? "нет связи" : "выключен");
  text(
    "hint",
    vpnBusy
      ? "Подтверди запрос Windows, если он появится."
      : up
        ? "Нажми кнопку, чтобы отключиться"
        : !model.items.length
          ? "Добавь подписку, чтобы выбрать сервер"
          : n.external
            ? "Перед подключением отключи другой VPN"
            : "Нажми кнопку, чтобы подключиться",
  );
  text(
    "indicator",
    n.external ? "Другой VPN активен" : up ? "Защищённое соединение" : "",
  );
  for (const id of ["tg", "zap"] as const) {
    btn(id).classList.toggle("on", live[id]);
    btn(id).setAttribute("aria-pressed", String(live[id]));
  }
  text(
    "elapsed",
    [Math.floor(secs / 3600), Math.floor(secs / 60) % 60, secs % 60]
      .map((i) => String(i).padStart(2, "0"))
      .join(":"),
  );
  for (const [i, id] of ["download", "upload"].entries()) {
    const h = hist[i],
      max = Math.max(1, ...h);
    text(
      id,
      size(
        prefs.speed ? (h.at(-1) ?? 0) : up ? (i ? n.tx : n.rx) : 0,
        prefs.speed,
      ),
    );
    const line = $(i ? "tx" : "rx");
    line.setAttribute(
      "points",
      Array.from(
        { length: 18 },
        (_, j) =>
          (100 * j) / 17 +
          "," +
          (30 - (28 * (h[j + h.length - 18] || 0)) / max),
      ).join(" "),
    );
    line.style.display = prefs.graphs && prefs.speed ? "" : "none";
  }
  $("vpn").classList.toggle("wait", vpnBusy);
  summary();
  lock();
}
async function poll() {
  if (polling) return;
  polling = true;
  try {
    const next = await api<Live | null>("status");
    if (!next) return;
    const now = performance.now(),
      dt = (now - lastTime) / 1000,
      n = next.network;
    if (live.seconds !== null && next.seconds === null && !vpnBusy)
      notify("Соединение VPN завершено");
    for (let i = 0; i < 2; i++) {
      const h = hist[i];
      if (!n.tun || next.seconds === null) h.length = 0;
      else
        h.push(
          live.seconds === null || !dt
            ? 0
            : Math.max(0, i ? n.tx - tx : n.rx - rx) / dt,
        );
      if (h.length > 18) h.shift();
    }
    rx = n.rx;
    tx = n.tx;
    lastTime = now;
    const refreshZap =
      settings.open && tab === 3 && next.zapActive !== live.zapActive;
    live = next;
    if (refreshZap) drawSettings();
    display();
  } catch (e) {
    text("indicator", "Сеть недоступна");
  } finally {
    polling = false;
  }
}
function switchPage(value: boolean) {
  servers = value;
  $("home").hidden = value;
  $("locations").hidden = !value;
  $("homeTab").classList.toggle("active", !value);
  $("serversTab").classList.toggle("active", value);
  const page = $(value ? "locations" : "home");
  page.classList.remove("enter");
  void page.offsetWidth;
  page.classList.add("enter");
  showMotion();
}
function cancelPing() {
  if (!running) return;
  sequence++;
  running = false;
  void api("cancel");
  lock();
}
async function home() {
  cancelPing();
  if (model.draft) {
    model = await api("discard");
    readings.clear();
  }
  input("url").value = "";
  switchPage(false);
  display();
}
function locations(editor = false) {
  if (!servers) {
    selected = model.selected;
    input("query").value = "";
    switchPage(true);
    list(true);
    feedback(
      live.seconds !== null
        ? "Отключи VPN, чтобы сменить сервер."
        : live.direct
          ? "Проверка напрямую через " + live.direct + " · в обход VPN"
          : "Нет прямого подключения",
    );
  }
  $("subscription").hidden = !editor && model.items.length > 0;
  text("fetch", model.saved ? "Загрузить" : "Загрузить серверы");
  input("url").placeholder = model.saved
    ? "Вставь новую ссылку на подписку"
    : "Ссылка на подписку https://…";
  input($("subscription").hidden ? "query" : "url").focus();
  lock();
}
function feedback(s: string) {
  text("feedback", s);
  $("feedback").title = s;
}
let visible: number[] = [],
  progress = 0,
  checkingIndex = -1;
function counts() {
  text(
    "total",
    "Показано " +
      visible.length +
      " из " +
      model.items.length +
      (running
        ? "  ·  Проверка " +
          progress +
          " / " +
          (checkingIndex < 0 ? model.items.length : 1)
        : readings.size
          ? "  ·  Задержка ↑"
          : ""),
  );
}
function latency(i: number) {
  const b = $("lag" + i);
  if (!b) return;
  const r = readings.get(i),
    ms = r?.median,
    pending =
      running &&
      (checkingIndex === -1 || checkingIndex === i) &&
      !completed.has(i);
  b.textContent = pending
    ? "…"
    : ms != null
      ? ms + " мс"
      : r
        ? r.first
          ? "Мало данных"
          : "Нет ответа"
        : "Проверить";
  b.style.setProperty(
    "--signal",
    pending
      ? "var(--art)"
      : ms == null
        ? "var(--edge)"
        : ms < 100
          ? "#40c97a"
          : ms < 200
            ? "#edb23b"
            : "#ed7366",
  );
  b.title =
    (r
      ? [
          r.first ? "Первый ответ — " + r.first + " мс" : "Нет первого ответа",
          r.samples.length ? "Замеры — " + r.samples.join(" · ") + " мс" : "",
          ms != null
            ? "Медиана — " +
              ms +
              " мс. Разброс — " +
              (Math.max(...r.samples) - Math.min(...r.samples)) +
              " мс"
            : "",
          r.reason,
        ]
          .filter(Boolean)
          .join("\n") + "\n"
      : "") + "Через профиль до www.gstatic.com. Нажми для повтора.";
}
function select(i: number) {
  $("row" + selected)?.classList.remove("selected");
  $("row" + selected)?.setAttribute("aria-selected", "false");
  selected = i;
  $("row" + i)?.classList.add("selected");
  $("row" + i)?.setAttribute("aria-selected", "true");
  lock();
}
function list(top = false) {
  const q = input("query").value.trim().toLowerCase();
  $("clear").hidden = !q;
  const ms = (i: number) => readings.get(i)?.median ?? Infinity;
  visible = model.items
    .map((p, i) => i)
    .filter((i) => {
      const p = model.items[i];
      return [p.name, p.protocol, p.transport, p.protection, p.format]
        .join(" ")
        .toLowerCase()
        .includes(q);
    })
    .sort((a, b) => ms(a) - ms(b) || a - b);
  const box = $("list");
  box.innerHTML =
    visible
      .map((i) => {
        const p = model.items[i];
        return (
          '<div class="server row" role="option" aria-selected="false" tabindex="0" id="row' +
          i +
          '" data-i="' +
          i +
          '"><div class="flag">' +
          flag(p.name) +
          '</div><div class="grow"><div class="name">' +
          esc(rowName(p)) +
          '</div><div class="meta"><em>' +
          esc(p.protocol) +
          "</em> · " +
          esc(p.transport) +
          "<span>" +
          (p.protection ? " · " + esc(p.protection) : "") +
          "</span>" +
          (p.format ? " · " + esc(p.format) : "") +
          '</div></div><button class="lag" id="lag' +
          i +
          '"></button><button class="more" title="Сведения о сервере">•••</button></div>'
        );
      })
      .join("") ||
    '<div class="empty">' +
      (q
        ? "Ничего не найдено"
        : "Список серверов пуст<br>Вставь ссылку от VPN-провайдера") +
      "</div>";
  visible.forEach(latency);
  select(visible.includes(selected) ? selected : (visible[0] ?? -1));
  if (top) box.scrollTop = 0;
  counts();
}
$("list").onclick = (e) => {
  const el = e.target as HTMLElement,
    row = el.closest<HTMLElement>(".server");
  if (!row) return;
  const i = Number(row.dataset.i),
    p = model.items[i];
  if (el.closest(".lag")) {
    if (!running && !busy) void check(i);
    return;
  }
  if (el.closest(".more")) {
    ask(
      rowName(p),
      [
        p.host + " · " + p.port,
        [p.protocol, p.transport, p.protection, p.format]
          .filter(Boolean)
          .join(" · "),
        $("lag" + i).title,
      ].join("\n"),
    );
    return;
  }
  select(i);
};
$("list").ondblclick = (e) => {
  if (
    !(e.target as HTMLElement).closest("button") &&
    (e.target as HTMLElement).closest(".server")
  )
    btn("apply").click();
};
input("query").oninput = () => list(true);
input("url").oninput = lock;
click("clear", () => {
  input("query").value = "";
  list(true);
  input("query").focus();
});
const completed = new Set<number>();
async function check(i = -1) {
  if (running) {
    cancelPing();
    list(true);
    feedback("Проверка остановлена");
    return;
  }
  if (!live.direct) {
    notify("Нет физического подключения Wi-Fi или Ethernet");
    return;
  }
  const seq = ++sequence;
  running = true;
  checkingIndex = i;
  progress = 0;
  completed.clear();
  visible.forEach(latency);
  lock();
  counts();
  feedback("Напрямую через " + live.direct + " · в обход VPN");
  try {
    await api("probe", { seq, index: i < 0 ? null : i });
    if (sequence === seq)
      feedback(
        "Проверено " + progress + " · " + live.direct + " · в обход VPN",
      );
  } catch (e) {
    if (sequence === seq) feedback(String(e));
  } finally {
    if (seq === sequence) {
      running = false;
      list(true);
      lock();
    }
  }
}
function update(refresh: boolean) {
  return task(async () => {
    const link = input("url").value.trim();
    if (!refresh && !link) {
      notify("Вставь HTTPS-ссылку");
      return;
    }
    cancelPing();
    feedback("Загружаю список…");
    try {
      model = await api(refresh ? "refresh" : "fetch", link);
      selected = model.selected;
      readings.clear();
      input("url").value = input("query").value = "";
      $("subscription").hidden = true;
      list(true);
      summary();
      feedback(
        model.draft ? "Выбери сервер для сохранения." : "Подписка обновлена.",
      );
    } catch (e) {
      feedback(String(e));
    }
  });
}
click("ping", () => check());
click("refresh", () => update(true));
$("subscription").onsubmit = (e) => {
  e.preventDefault();
  void update(false);
};
click("paste", async () => {
  try {
    input("url").value = await navigator.clipboard.readText();
    lock();
  } catch {
    notify("Вставь ссылку с помощью Ctrl+V");
  }
});
click("apply", () =>
  task(async () => {
    cancelPing();
    model = await api("apply", selected);
    await home();
  }),
);
click("homeTab", () => task(home));
click("serversTab", () => locations());
click("edit", () => locations(true));
click("server", () => locations());
for (const key of ["tg", "zap"] as const)
  click(key, () =>
    task(async () => {
      await api(key, !live[key]);
      await poll();
    }),
  );
click("vpn", () =>
  task(async () => {
    if (!model.items.length) {
      locations(true);
      return;
    }
    if (live.network.external && live.seconds === null) {
      notify("Перед подключением отключи другой VPN");
      return;
    }
    const starting = live.seconds === null;
    vpnBusy = true;
    cloud.charge(true);
    display();
    try {
      await api("vpn");
      cloud.ripple(starting ? 1 : -1);
    } finally {
      vpnBusy = false;
      cloud.charge(false);
      await poll();
      display();
    }
  }),
);
click("min", () => win("min"));
click("close", () => win("close"));
$("bar").onmousedown = (e) => {
  if (e.button === 0 && !(e.target as HTMLElement).closest("button"))
    win("drag");
};
const tabs = [
  "Общие",
  "Оформление",
  "Подключение",
  "Zapret",
  "TGWSProxy",
  "О программе",
];
const section = (s: string) => "<h3>" + s + "</h3>";
const choice = (key: "theme" | "shape" | "rate", values: string[]) =>
  '<div class="choices">' +
  values
    .map(
      (v, i) =>
        '<button data-k="' +
        key +
        '" data-v="' +
        i +
        '" class="' +
        (+edit[key] === i ? "choice" : "") +
        '" ' +
        (key === "rate" && (!edit.motion || edit.shape === 3)
          ? "disabled"
          : "") +
        ">" +
        v +
        "</button>",
    )
    .join("") +
  "</div>";
function option(k: keyof Prefs, title: string, help: string, disabled = false) {
  return (
    '<button class="option ' +
    (edit[k] ? "on" : "") +
    '" data-k="' +
    k +
    '" ' +
    (disabled ? "disabled" : "") +
    "><span>" +
    title +
    "<p>" +
    help +
    '</p></span><span class="switch"></span></button>'
  );
}
function details(rows: Record<string, string>) {
  return (
    '<div class="details">' +
    Object.entries(rows)
      .map(([k, v]) => "<label>" + k + "</label><span>" + esc(v) + "</span>")
      .join("") +
    "</div>"
  );
}
function zapOptions() {
  const names = model.zapProfiles ?? ["General"];
  const groups = [
    "Основной",
    "Альтернативные",
    "Экспериментальный",
    "FAKE TLS AUTO",
    "SIMPLE FAKE",
  ];
  const group = (name: string) =>
    name === "General"
      ? 0
      : name.startsWith("ALT")
        ? 1
        : name === "EXP"
          ? 2
          : name.startsWith("FAKE")
            ? 3
            : 4;
  const options = groups
    .map(
      (label, g) =>
        '<optgroup label="' +
        label +
        '">' +
        names
          .map((name, i) =>
            group(name) === g
              ? '<option value="' +
                i +
                '" ' +
                (i === edit.zapProfile ? "selected" : "") +
                ">" +
                esc(name) +
                "</option>"
              : "",
          )
          .join("") +
        "</optgroup>",
    )
    .join("");
  return (
    '<label class="zap-label" for="zapProfile">Профиль Zapret</label><select id="zapProfile">' +
    options +
    '</select><p id="zapHint">' +
    zapHint() +
    "</p>"
  );
}
function zapHint() {
  if (live.zap && live.zapActive !== edit.zapProfile)
    return "После сохранения выключи и снова включи Zapret, чтобы применить профиль.";
  return "Сохрани выбор. При следующем включении Zapret запустится с этим профилем.";
}
$("pane").addEventListener("change", (e) => {
  const field = e.target;
  if (field instanceof HTMLSelectElement && field.id === "zapProfile") {
    edit.zapProfile = Number(field.value);
    text("zapHint", zapHint());
  }
});
function drawSettings() {
  text("title", tabs[tab]);
  $("tabs").innerHTML = tabs
    .map(
      (s, i) =>
        (["Приложение", "", "", "Сервисы", "", "Сведения"][i]
          ? "<small>" +
            ["Приложение", "", "", "Сервисы", "", "Сведения"][i] +
            "</small>"
          : "") +
        '<button class="tab ' +
        (i === tab ? "active" : "") +
        '" data-tab="' +
        i +
        '">' +
        icon(["general", "look", "net", "zap", "tg", "info"][i]) +
        s +
        "</button>",
    )
    .join("");
  const p = model.items[model.selected],
    html = [
      () =>
        option(
          "tray",
          "Сворачивать в трей",
          "Крестик скрывает приложение, VPN продолжает работать.",
        ) +
        option(
          "speed",
          "Показывать скорость",
          "При отключении показывается объём трафика за сеанс.",
        ) +
        option(
          "graphs",
          "Графики скорости",
          "Отображать последние измерения загрузки и отдачи.",
          !edit.speed,
        ) +
        option(
          "motion",
          "Анимации интерфейса",
          "Движение частиц и плавные переходы.",
        ) +
        option(
          "mouse",
          "Реакция на мышь",
          "Подсветка, волна и перетаскивание рядом с частицами.",
          !edit.motion || edit.shape === 3,
        ),
      () =>
        section("Тема") +
        choice("theme", ["Графит", "Светлая", "Океан", "Аметист"]) +
        section("Акцент") +
        '<div class="tints">' +
        ["", "568BFF", "29D5AA", "A67AFF", "FF639F", "FF783E", "F3BE4B"]
          .map(
            (c) =>
              '<button title="' +
              (c || "Цвет темы") +
              '" class="' +
              (c === edit.hex ? "choice" : "") +
              '" data-color="' +
              c +
              '" style="--swatch:#' +
              (c || palettes[edit.theme][9]) +
              '"></button>',
          )
          .join("") +
        '<input id="hex" maxlength="7" value="#' +
        (edit.hex || palettes[edit.theme][9]) +
        '"></div>' +
        section("Форма частиц") +
        choice("shape", ["Кольцо", "Волна", "Сфера", "Нет"]) +
        section("Скорость движения") +
        choice("rate", ["Плавная", "Обычная", "Быстрая"]) +
        '<div class="row"><button id="reset" class="outline">Сбросить оформление</button>' +
        (edit.shape !== 3
          ? '<canvas width="614" height="322" id="sample"></canvas>'
          : "") +
        "</div>",
      () =>
        section("Состояние сети") +
        details({
          VPN:
            live.seconds != null
              ? "Подключён"
              : live.network.external
                ? "Другой VPN активен"
                : "Выключен",
          Сервер: p ? rowName(p) : "Не выбран",
          Протокол: p?.protocol || "—",
          Серверов: String(model.items.length),
          "Адаптер VPN": "PulseTun",
          "Проверка пинга": live.direct || "Нет прямого подключения",
        }) +
        "<p>Проверка пинга подключается к серверам подписки напрямую через физический адаптер. Они увидят адрес провайдера. Остальной трафик использует обычные маршруты Windows.</p>",
      () =>
        zapOptions() +
        details({
          Состояние: live.zap ? "Включён" : "Выключен",
          "Активный профиль": live.zap
            ? (model.zapProfiles?.[live.zapActive ?? 0] ?? "General")
            : "—",
          Модуль: "VeyraNetwork",
        }) +
        "<p>При включении Windows запросит права администратора для сетевого модуля. При выходе из Veyra фильтр отключится.</p>",
      () =>
        section("Прокси для Telegram") +
        details({
          Состояние: live.tg
            ? live.ready
              ? "Включён"
              : "Порт недоступен"
            : "Выключен",
          Модуль: "Встроенный · 1.12.0",
          Адрес: "127.0.0.1",
          Порт: String(live.port || "Неизвестен"),
        }) +
        "<p>Включи TGWSProxy на главной странице, затем подтверди добавление прокси в Telegram. При выходе из Veyra соединение закроется.</p>" +
        '<button class="outline" id="tgLink" ' +
        (live.tg ? "" : "disabled") +
        ">Открыть в Telegram</button>",
      () =>
        section("Veyra VPN") +
        details({
          Версия: "3.1.0",
          Платформа: "Windows x64",
          Клиент: "Rust · TypeScript · Tauri",
          Ядро: "Xray 26.11.9",
        }) +
        "<p>Ссылка и список профилей хранятся локально с защитой Windows DPAPI. При выходе VPN, Zapret и TGWSProxy отключаются.</p>",
    ];
  $("pane").innerHTML = html[tab]();
  $("pane").scrollTop = 0;
  theme(edit);
  if (tab === 1) {
    input("hex").oninput = () => {
      const v = input("hex").value.replace(/^#/, "").toUpperCase();
      if (/^[A-F0-9]{6}$/.test(v)) {
        edit.hex = v;
        theme(edit);
      }
    };
    click("reset", () => {
      Object.assign(edit, {
        theme: 0,
        hex: "",
        shape: 0,
        rate: 1,
        mouse: true,
      });
      drawSettings();
    });
  }
}
click("prefs", () => {
  edit = { ...prefs };
  tab = 0;
  settings.showModal();
  drawSettings();
});
$("tabs").onclick = (e) => {
  const b = (e.target as Element).closest<HTMLElement>("[data-tab]");
  if (b) {
    tab = Number(b.dataset.tab);
    drawSettings();
  }
};
$("pane").onclick = (e) => {
  const b = (e.target as Element).closest("button");
  if (!b) return;
  if (b.id === "tgLink") {
    void api("tg_link").catch((e) => notify(String(e)));
    return;
  }
  const { k, v, color } = b.dataset;
  if (color !== undefined) edit.hex = color;
  else if (k) {
    const draft = edit as any;
    draft[k] = v === undefined ? !draft[k] : +v;
  } else return;
  drawSettings();
};
for (const id of ["cancel", "dismiss"]) click(id, () => settings.close());
settings.onclose = () => {
  $("pane").innerHTML = "";
  theme(prefs);
  display();
};
click("quit", () => win("exit"));
click("save", () =>
  task(async () => {
    if (tab === 1 && !/^#?[0-9a-f]{6}$/i.test(input("hex").value)) {
      notify("Проверь код цвета HEX");
      return;
    }
    model = await api("prefs", encode(edit));
    prefs = { ...edit };
    settings.close();
  }),
);
document.addEventListener("keydown", (e) => {
  if (popup.open) return;
  if (settings.open) {
    if (e.ctrlKey && e.code === "KeyS") {
      e.preventDefault();
      btn("save").click();
    }
    return;
  }
  if (busy) return;
  if (e.ctrlKey && e.code === "KeyF") {
    e.preventDefault();
    locations();
  }
  if (e.key === "Escape" && servers) {
    if (input("query").value) btn("clear").click();
    else btn("homeTab").click();
  }
  if (
    servers &&
    e.key === "Enter" &&
    document.activeElement?.tagName !== "BUTTON" &&
    document.activeElement !== input("url")
  )
    btn("apply").click();
  if (servers && ["ArrowDown", "ArrowUp"].includes(e.key) && visible.length) {
    e.preventDefault();
    select(
      visible[
        Math.max(
          0,
          Math.min(
            visible.length - 1,
            visible.indexOf(selected) + (e.key === "ArrowDown" ? 1 : -1),
          ),
        )
      ],
    );
    $("row" + selected).scrollIntoView({ block: "nearest" });
  }
});
document.addEventListener("contextmenu", (e) => {
  if (!(e.target instanceof HTMLInputElement)) e.preventDefault();
});
async function start() {
  try {
    await bridge.event.listen(
      "sample",
      ({
        payload,
      }: {
        payload: { seq: number; index: number; reading: Reading };
      }) => {
        if (sequence !== payload.seq) return;
        readings.set(payload.index, payload.reading);
        completed.add(payload.index);
        progress++;
        latency(payload.index);
        counts();
      },
    );
    await bridge.event.listen("confirm-exit", () =>
      ask("Закрыть Veyra?", "При выходе VPN отключится.", true),
    );
    await bridge.event.listen("notice", ({ payload }: { payload: string }) =>
      notify(payload),
    );
    model = await api("init");
    selected = model.selected;
    prefs = parsePrefs(model.options);
    if (!model.zapProfiles?.[prefs.zapProfile]) prefs.zapProfile = 0;
    theme(prefs);
    display();
    await poll();
    if (model.error) notify(model.error);
    setInterval(poll, 1000);
  } catch (e) {
    notify(String(e));
  } finally {
    await win("ready");
  }
}
void start();
