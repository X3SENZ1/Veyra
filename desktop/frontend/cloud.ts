function particles(canvas: HTMLCanvasElement) {
  const Width = 614,
    Height = 322,
    Rings = 294,
    Strands = 76,
    Tau = 2 * Math.PI,
    CX = 333,
    CY = 161;
  const ctx = canvas.getContext("2d", { alpha: false })!,
    bitmap = ctx.createImageData(Width, Height),
    pixels = new Uint32Array(bitmap.data.buffer),
    energy = new Int32Array(pixels.length),
    colors = new Uint32Array(1024);
  const series = (n: number, fn: (v: number, i: number) => number) =>
    Float64Array.from({ length: n }, (_, i) => fn((i * Tau) / n, i));
  const x = series(Rings, Math.cos),
    y = series(Rings, Math.sin),
    a = series(Rings, (v) => v),
    vx = series(Strands, Math.cos),
    vy = series(Strands, Math.sin),
    vc = series(Strands, (v) => Math.cos(v * 3)),
    vs = series(Strands, (v) => Math.sin(v * 3)),
    radius = series(Strands, (_, j) =>
      j % 4 ? 1 : 0.58 + 0.69 * Math.random(),
    ),
    noise = series(Rings * Strands, () => Math.random() - 0.5);
  let sinY = 0,
    sinP = 0,
    cosY = 1,
    cosP = 1,
    scaleFactor = 1,
    brightness = 1,
    field = 0,
    pull = 0,
    mouseX = CX,
    mouseY = CY,
    inverseRadius2 = 0,
    forceFactor = 0,
    spinFactor = 0,
    dragX = 0,
    dragY = 0,
    transform = false;
  let yaw = 0,
    pitch = 0,
    over = false,
    down = false,
    tx = CX,
    ty = CY,
    connecting = false,
    shape = 0,
    rate = 1.35,
    moving = true,
    interactive = true;
  const waves: {
    X: number;
    Y: number;
    Sign: number;
    Min2: number;
    Max2: number;
    Progress: number;
    Radius: number;
    Strength: number;
  }[] = [];
  function Dot(sx: number, sy: number, light: number, depth: number) {
    if (transform) {
      let xx = sx - CX,
        yy = sy - CY;
      let z = depth * cosY - xx * sinY;
      sx = CX + scaleFactor * (xx * cosY + depth * sinY);
      sy = CY + scaleFactor * (yy * cosP + z * sinP);
      light *= brightness;
      if (field > 0) {
        let dx = sx - mouseX,
          dy = sy - mouseY;
        let f = 1 - (dx * dx + dy * dy) * inverseRadius2;
        if (f > 0) {
          f *= f * field;
          sx += (dx * forceFactor - dy * spinFactor + dragX) * f;
          sy += (dy * forceFactor + dx * spinFactor + dragY) * f;
          light *= 1 + f * (2.5 + pull);
        }
      }
      for (let i = 0; i < waves.length; i++) {
        let dx = sx - waves[i].X,
          dy = sy - waves[i].Y,
          d2 = dx * dx + dy * dy;
        if (d2 < waves[i].Min2 || d2 > waves[i].Max2) continue;
        const w = waves[i];
        let d = Math.sqrt(d2),
          p = (d - w.Radius) / 56;
        let edge = 1 - p * p;
        let k = w.Strength * edge * edge;
        let shift = (k * (18 + 22 * p) * w.Sign) / (d + 2);
        sx += dx * shift;
        sy += dy * shift;
        light *= 1 + 2.7 * k;
      }
    }
    let ix = sx | 0,
      iy = sy | 0;
    if (ix < 1 || iy < 1 || ix >= Width - 1 || iy >= Height - 1) return;
    if (sx <= 44) return;
    if (sy < 32) light *= sy / 32;
    else if (sy > Height - 32) light *= (Height - sy) / 32;
    if (sx < 86) light *= (sx - 44) / 42;
    let p = iy * Width + ix;
    let fx = sx - ix,
      fy = sy - iy;
    let left = light * (1 - fx),
      right = light * fx;
    energy[p] += left * (1 - fy);
    energy[p + 1] += right * (1 - fy);
    energy[p + Width] += left * fy;
    energy[p + Width + 1] += right * fy;
  }
  function Wave(t: number) {
    for (let i = 0; i < Rings; i++) {
      let u = i / Rings,
        axis = 49 + u * 578;
      let first = 54 * Math.sin(7.5 * u + t * 0.63),
        second = 51 * Math.cos(u * 8.3 - t * 0.49);
      let sweep = 32 * Math.sin(10 * u - t * 0.53);
      let bend = 31 * Math.cos(4 * u - 0.42 * t);
      let fade = Math.min(1, u * 7);
      for (let j = 0; j < Strands; j++) {
        let z = j / (Strands - 1);
        let n = noise[i * Strands + j];
        let px = axis + bend * vx[j] + n;
        let py =
          150 +
          (z - 0.5) * 122 +
          first * vx[j] +
          second * vy[j] +
          sweep +
          n * 2.7;
        Dot(px, py, (105 + 68 * z + n * 96) * fade, (z - 0.5) * 140);
      }
    }
  }
  const rotatedX = new Float64Array(Rings),
    rotatedZ = new Float64Array(Rings),
    bulge = new Float64Array(Rings);
  function Sphere(t: number) {
    let rot = t * 0.24,
      s = Math.sin(rot),
      c = Math.cos(rot);
    for (let i = 0; i < Rings; i++) {
      let xx = (rotatedX[i] = x[i] * c - y[i] * s),
        zz = (rotatedZ[i] = x[i] * s + y[i] * c);
      bulge[i] = 8 * (xx * xx - zz * zz);
    }
    for (let j = 0; j < Strands; j++) {
      let lat = Math.PI * ((j + 0.5) / Strands - 0.5);
      let height = Math.sin(lat),
        width = Math.cos(lat);
      let twist = Math.sin(4 * lat + t * 0.45) * 0.34,
        ct = Math.cos(twist),
        st = Math.sin(twist);
      for (let i = 0; i < Rings; i++) {
        let n = noise[i * Strands + j];
        let xx = rotatedX[i],
          zz = rotatedZ[i];
        let r = 139 + bulge[i] * width + 3 * n;
        let px = width * (xx * ct - zz * st),
          depth = width * (xx * st + zz * ct);
        let py = height * 0.973 + depth * 0.23;
        let scale = r * (1 + depth * 0.09);
        Dot(
          333 + scale * (px * 0.92 + py * 0.39),
          161 + scale * (py * 0.92 - px * 0.39),
          (120 + 70 * depth + n * 96) * (0.36 + 0.67 * width),
          r * (depth * 0.973 - height * 0.23),
        );
      }
    }
  }

  const strandW = new Float64Array(Strands),
    strandH = new Float64Array(Strands);
  function Ring(t: number) {
    let turn = 0.29 * t;
    let cos = Math.cos(turn),
      sin = Math.sin(turn);
    let tilt = 0.26 + 0.05 * Math.sin(t * 0.31);
    for (let j = 0; j < Strands; j++) {
      strandW[j] = vx[j] * cos - vy[j] * sin;
      strandH[j] = vx[j] * sin + vy[j] * cos;
    }
    for (let i = 0; i < Rings; i++) {
      let u = a[i];
      let rad =
        183 + 16 * Math.sin(3 * u + t * 0.36) + 12 * Math.cos(u * 2 - t * 0.19);
      let bend =
        32 * Math.sin(2 * u - 0.42 + t * 0.36) +
        14 * Math.cos(3 * u + t * 0.23);
      let twist = 2 * u + 0.73 * Math.sin(3 * u + t * 0.31) + 0.87 + t * 0.24;
      let sc = Math.cos(twist),
        ss = Math.sin(twist);
      let size = 54 + 14 * Math.cos(3 * u + t * 0.36);
      let dx = x[i],
        dy = y[i];
      for (let j = 0; j < Strands; j++) {
        let n = noise[i * Strands + j];
        let w = strandW[j],
          h = strandH[j];
        let offset = radius[j] * (1 + 0.31 * (vs[j] * sc + vc[j] * ss));
        let r = rad + size * w * offset;
        let z = bend + size * h * offset;
        let jitter = (j % 4 == 0 ? 13 : 1.55) * n;
        let depth = dy * r * 0.89 - z * 0.43;
        let scale = 1 + depth * 0.00039;
        let xx = dx * r * scale;
        let yy = (dy * r * 0.47 + z * 0.87) * scale;
        let sx = 338 + xx * 1.04 + yy * tilt + jitter;
        let sy = 157 + (yy - xx * tilt) * 0.86 + jitter * 0.7;
        let light = (147 + 0.27 * depth + 98 * n) * (j % 4 == 0 ? 0.55 : 1);
        if (j % 17 == 0) light *= 1.75;
        Dot(sx, sy, light, depth * 0.7);
      }
    }
  }

  function near() {
    if (!over || !interactive || !moving) return 0;
    let d = 42 * 42;
    for (let j = Math.max(0, ty - 42); j <= Math.min(321, ty + 42); j++)
      for (let k = Math.max(0, tx - 42); k <= Math.min(613, tx + 42); k++) {
        if (energy[j * Width + k] < 24) continue;
        d = Math.min(d, (tx - k) ** 2 + (ty - j) ** 2);
        if (d <= 144) return 1;
      }
    const f = (42 - Math.sqrt(d)) / 30;
    return f * f * (3 - 2 * f);
  }
  function ripple(sign = 1, X = CX, Y = CY) {
    if (!moving || canvas.hidden) return;
    if (waves.length === 3) waves.shift();
    waves.push({
      X,
      Y,
      Sign: sign,
      Min2: 0,
      Max2: 0,
      Progress: 0,
      Radius: 0,
      Strength: 0,
    });
  }
  function locate(e: PointerEvent) {
    const r = canvas.getBoundingClientRect();
    tx = Math.round(((e.clientX - r.left) * Width) / r.width);
    ty = Math.round(((e.clientY - r.top) * Height) / r.height);
    over = true;
    if (field < 0.01) {
      mouseX = tx;
      mouseY = ty;
    }
  }
  canvas.onpointermove = locate;
  canvas.onpointerdown = (e) => {
    locate(e);
    const n = near();
    if (e.button === 0 && n > 0) {
      down = true;
      ripple(n, tx, ty);
    }
  };
  canvas.onpointerleave = () => {
    over = down = false;
  };
  canvas.onpointerup = () => (down = false);
  window.addEventListener("blur", () => {
    over = down = false;
  });
  const clamp = (v: number) => Math.max(-1, Math.min(1, v));
  function step(dt: number, t: number) {
    const prox = near(),
      q = 1 - Math.exp(-dt * 20),
      m = prox < field ? q : 1 - Math.exp(-dt * 8);
    if (prox) {
      mouseX += (tx - mouseX) * q;
      mouseY += (ty - mouseY) * q;
    }
    field += (prox - field) * m;
    pull += ((down ? prox : 0) - pull) * q;
    yaw += (prox * clamp((tx - CX) / 282) * (0.34 + 0.36 * pull) - yaw) * m;
    pitch += (prox * clamp((ty - CY) / 164) * (0.22 + 0.28 * pull) - pitch) * m;
    sinY = Math.sin(yaw);
    cosY = Math.cos(yaw);
    cosP = Math.cos(pitch);
    sinP = Math.sin(pitch);
    inverseRadius2 = 1 / (102 + 88 * pull) ** 2;
    forceFactor = 0.57 - 1.28 * pull;
    spinFactor = 0.23 + 0.6 * pull;
    dragX = clamp((tx - mouseX) / 50) * 33 * pull;
    dragY = clamp((ty - mouseY) / 50) * 33 * pull;
    const beat = connecting ? 0.58 + 0.42 * Math.sin(t * 6) : 0;
    brightness = 1 + 0.8 * beat;
    scaleFactor = 1 - 0.13 * beat;
    for (let k = waves.length - 1; k >= 0; k--) {
      const w = waves[k],
        u = (w.Progress += dt * (0.8 + 0.13 * rate));
      if (u >= 1) {
        waves.splice(k, 1);
        continue;
      }
      w.Radius = 550 * u * (1.34 - 0.34 * u);
      w.Min2 = Math.max(0, w.Radius - 56) ** 2;
      w.Max2 = (w.Radius + 56) ** 2;
      w.Strength = 1 - u * u;
    }
    transform = waves.length > 0 || connecting || field > 0.001 || pull > 0.001;
  }
  let phase = 0,
    prev = 0,
    raf = 0,
    visible = true;
  function draw() {
    if (shape === 3) return;
    energy.fill(0);
    [Ring, Wave, Sphere][shape](phase);
    for (let i = 0; i < energy.length; i++)
      pixels[i] = colors[Math.min(1023, energy[i])];
    ctx.putImageData(bitmap, 0, 0);
    const mini = document.querySelector<HTMLCanvasElement>("#sample");
    if (mini) mini.getContext("2d")!.drawImage(canvas, 0, 0);
  }
  function frame(now: number) {
    const dt = Math.min(0.09, (now - prev) / 1000);
    if (dt >= (document.hasFocus() || over ? 0.01 : 0.074)) {
      prev = now;
      phase += dt * rate;
      step(dt, now / 1000);
      draw();
    }
    raf = requestAnimationFrame(frame);
  }
  function play() {
    cancelAnimationFrame(raf);
    prev = performance.now();
    if (visible && moving && shape !== 3 && !document.hidden)
      raf = requestAnimationFrame(frame);
  }
  document.addEventListener("visibilitychange", play);
  return {
    ripple,
    charge: (v: boolean) => (connecting = v),
    show: (v: boolean) => {
      visible = v;
      if (!v) over = down = false;
      play();
    },
    configure(
      bg: string,
      ink: string,
      mode: number,
      speed: number,
      motion: boolean,
      mouse: boolean,
    ) {
      shape = mode;
      rate = [0.62, 1.35, 2.45][speed];
      moving = motion;
      interactive = mouse;
      canvas.hidden = mode === 3;
      waves.length = 0;
      field = pull = yaw = pitch = 0;
      transform = false;
      for (let j = 0; j < 1024; j++) {
        let c = 0xff000000;
        for (let k = 0; k < 3; k++) {
          const channel = (v: string) =>
              parseInt(v.slice(2 * k, 2 * k + 2), 16),
            lo = channel(bg),
            hi = channel(ink);
          let v = lo + (hi - lo) * Math.min(1, j / 222);
          if (j > 222 && parseInt(bg.slice(0, 2), 16) < 150)
            v += ([230, 246, 255][k] - v) * Math.min(0.68, (j - 222) / 1050);
          c |= Math.round(v) << (8 * k);
        }
        colors[j] = c;
      }
      draw();
      play();
    },
  };
}
