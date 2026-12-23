// Container port at dusk, all geometry and textures made here (no downloaded model or picture).
// createPortScene(canvas, { labels, onHover, onPick, onReady }) -> { setLevel, focus, stop }
import {
  ACESFilmicToneMapping, AdditiveBlending, BackSide, BoxGeometry, BufferAttribute, BufferGeometry, CanvasTexture, Color,
  ConeGeometry, CubeCamera, CylinderGeometry, DirectionalLight, DoubleSide, FogExp2, Group, HalfFloatType, HemisphereLight,
  InstancedMesh, LinearMipmapLinearFilter, Matrix4, Mesh, MeshBasicMaterial, MeshStandardMaterial, Object3D, PCFShadowMap, PerspectiveCamera, Plane,
  PlaneGeometry, PMREMGenerator, Points, Raycaster, RepeatWrapping, Scene, ShaderMaterial, SphereGeometry, SpotLight, Sprite, SpriteMaterial,
  SRGBColorSpace, TextureLoader, Vector2, Vector3, WebGLCubeRenderTarget, WebGLRenderer,
} from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { Water } from 'three/examples/jsm/objects/Water.js';
import concreteUrl from './concrete_diff.jpg'; // Poly Haven concrete_floor_worn_001, CC0
import concreteNormalUrl from './concrete_nor_gl.jpg';

/* ---------- helpers ---------- */
let seed = 7;
const rnd = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
const pick = (list) => list[Math.floor(rnd() * list.length)];
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

/** Tileable fractal noise, 0..1. */
function noise(size, cells, octaves) {
  const out = new Float32Array(size * size);
  let amp = 1; let sum = 0;
  for (let o = 0; o < octaves; o++) {
    const n = cells << o; const grid = Float32Array.from({ length: n * n }, rnd);
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const fx = (x / size) * n; const fy = (y / size) * n; const x0 = fx | 0; const y0 = fy | 0;
      let tx = fx - x0; let ty = fy - y0; tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
      const x1 = (x0 + 1) % n; const y1 = (y0 + 1) % n;
      const a = grid[y0 * n + x0]; const b = grid[y0 * n + x1]; const c = grid[y1 * n + x0]; const d = grid[y1 * n + x1];
      out[y * size + x] += amp * (a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty);
    }
    sum += amp; amp *= 0.5;
  }
  for (let i = 0; i < out.length; i++) out[i] /= sum;
  return out;
}

function paint(w, h, draw, { color = true, repeat } = {}) {
  const c = document.createElement('canvas'); c.width = w; c.height = h;
  draw(c.getContext('2d', { willReadFrequently: true }), w, h);
  const t = new CanvasTexture(c);
  if (color) t.colorSpace = SRGBColorSpace;
  t.anisotropy = 8;
  if (repeat) { t.wrapS = t.wrapT = RepeatWrapping; t.repeat.set(repeat[0], repeat[1]); }
  return t;
}
function pixels(size, fn, opt) {
  return paint(size, size, (g) => {
    const im = g.createImageData(size, size);
    for (let i = 0; i < size * size; i++) { const p = fn(i, i % size, (i / size) | 0); im.data[i * 4] = p[0]; im.data[i * 4 + 1] = p[1]; im.data[i * 4 + 2] = p[2]; im.data[i * 4 + 3] = 255; }
    g.putImageData(im, 0, 0);
  }, opt);
}
function normalsOf(h, size, power, opt) {
  return pixels(size, (i, x, y) => {
    const at = (a, b) => h[((b + size) % size) * size + ((a + size) % size)];
    const dx = (at(x - 1, y) - at(x + 1, y)) * power; const dy = (at(x, y - 1) - at(x, y + 1)) * power; const l = 1 / Math.hypot(dx, dy, 1);
    return [(dx * l * 0.5 + 0.5) * 255, (dy * l * 0.5 + 0.5) * 255, (l * 0.5 + 0.5) * 255];
  }, { color: false, ...opt });
}
const box = (w, h, d, x, y, z, rz = 0, rx = 0) => {
  const g = new BoxGeometry(w, h, d); if (rx) g.rotateX(rx); if (rz) g.rotateZ(rz); return g.translate(x, y, z);
};
const tint = (g, hex) => {
  const c = new Color(hex); const n = g.attributes.position.count; const a = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) c.toArray(a, i * 3);
  g.setAttribute('color', new BufferAttribute(a, 3)); return g;
};

/* ---------- container with real pressed-steel ribs ---------- */
function containerGeometry(L, H = 2.6, W = 2.44) {
  const pos = []; const uv = [];
  const quad = (a, b, c, d) => { for (const p of [a, b, c, a, c, d]) { pos.push(p[0], p[1], p[2]); uv.push(p[3], p[4]); } };
  const wall = (len, at, y0, y1, turnY) => { // trapezoid ribs along the wall
    const pitch = 0.276; const n = Math.round((len - 0.32) / pitch); const step = (len - 0.32) / n; const dep = 0.046;
    const pts = [];
    for (let i = 0; i < n; i++) { const x = -len / 2 + 0.16 + i * step; pts.push([x, 0], [x + step * 0.25, 0], [x + step * 0.5, -dep], [x + step * 0.75, -dep]); }
    pts.push([len / 2 - 0.16, 0]);
    const s = Math.sin(turnY); const c = Math.cos(turnY);
    const put = ([x, z], y) => { const zz = at + z; return [x * c + zz * s, y, -x * s + zz * c, x / len + 0.5, y / H]; };
    for (let i = 0; i < pts.length - 1; i++) quad(put(pts[i], y0), put(pts[i + 1], y0), put(pts[i + 1], y1), put(pts[i], y1));
  };
  const o = -0.03;
  wall(L, W / 2 + o, 0.16, H - 0.1, 0); wall(L, W / 2 + o, 0.16, H - 0.1, Math.PI);
  wall(W, L / 2 + o, 0.16, H - 0.1, Math.PI / 2); wall(W, L / 2 + o, 0.16, H - 0.1, -Math.PI / 2);
  const skin = new BufferGeometry();
  skin.setAttribute('position', new BufferAttribute(new Float32Array(pos), 3)); skin.setAttribute('uv', new BufferAttribute(new Float32Array(uv), 2));
  skin.computeVertexNormals();
  const parts = [box(L - 0.1, 0.05, W - 0.1, 0, H - 0.06, 0)];
  for (const z of [-1, 1]) {
    parts.push(box(L, 0.16, 0.09, 0, 0.08, z * (W / 2 - 0.045)), box(L, 0.1, 0.07, 0, H - 0.05, z * (W / 2 - 0.035)));
    for (const x of [-1, 1]) {
      parts.push(box(0.16, H, 0.14, x * (L / 2 - 0.08), H / 2, z * (W / 2 - 0.07)));
      for (const y of [0.06, H - 0.06]) parts.push(box(0.2, 0.13, 0.18, x * (L / 2 - 0.09), y, z * (W / 2 - 0.08)));
    }
  }
  for (const x of [-1, 1]) for (const z of [-0.72, -0.3, 0.3, 0.72]) parts.push(box(0.05, H - 0.4, 0.05, x * (L / 2 + 0.01), H / 2, z)); // door bars
  const frame = parts.map((g) => { const n = g.toNonIndexed(); const p = n.attributes.position; const u = n.attributes.uv; for (let i = 0; i < p.count; i++) u.setXY(i, p.getX(i) / L + 0.5, p.getY(i) / H); return n; });
  return mergeGeometries([skin, ...frame]);
}

function dirt(g, w, h, strength = 1) { // streaks from the roof edge, rust at the seams
  for (let i = 0; i < 150 * strength; i++) {
    const x = rnd() * w; const len = h * (0.12 + rnd() * rnd() * 0.75); const gr = g.createLinearGradient(0, 0, 0, len); const rust = rnd() > 0.72;
    gr.addColorStop(0, rust ? `rgba(104,52,22,${0.12 + rnd() * 0.24})` : `rgba(22,20,16,${0.05 + rnd() * 0.13})`); gr.addColorStop(1, 'rgba(30,24,18,0)');
    g.fillStyle = gr; g.fillRect(x, 0, 1 + rnd() * 7, len);
  }
  for (let i = 0; i < 90 * strength; i++) {
    const x = rnd() * w; const y = rnd() > 0.5 ? h - rnd() * h * 0.12 : rnd() * h; const r = 1 + rnd() * rnd() * 11;
    g.fillStyle = `rgba(${92 + rnd() * 40},${44 + rnd() * 18},18,${0.12 + rnd() * 0.35})`; g.beginPath(); g.ellipse(x, y, r * 1.5, r, rnd() * 3, 0, 7); g.fill();
  }
  const gr = g.createLinearGradient(0, h * 0.72, 0, h); gr.addColorStop(0, 'rgba(40,32,24,0)'); gr.addColorStop(1, 'rgba(40,32,24,.38)'); g.fillStyle = gr; g.fillRect(0, 0, w, h);
}

/* ---------- sky, drawn once into a cube map ---------- */
const SUN = new Vector3(0.9, 0.05, -0.41).normalize();
const skyMaterial = () => new ShaderMaterial({
  side: BackSide, depthWrite: false, uniforms: { sun: { value: SUN } },
  vertexShader: 'varying vec3 d; void main(){ d = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
  fragmentShader: `varying vec3 d; uniform vec3 sun;
    float h(vec2 p){ p = fract(p*vec2(123.34,456.21)); p += dot(p,p+45.32); return fract(p.x*p.y); }
    float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*f*(f*(f*6.-15.)+10.); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
    float fbm(vec2 p){ float a=.5,s=0.; mat2 m=mat2(1.6,1.2,-1.2,1.6); for(int i=0;i<7;i++){ s+=a*n(p); p=m*p; a*=.5; } return s; }
    void main(){
      vec3 v = normalize(d); float y = max(v.y, 0.); float s = max(dot(v, sun), 0.);
      vec3 zen = vec3(.006,.022,.060), mid = vec3(.020,.075,.140), low = vec3(.74,.30,.115);
      vec3 c = mix(mid, zen, smoothstep(.08,.62,y));
      float side = .16 + .84*pow(s*.5+.5, 4.);
      c = mix(c, low*side*side + vec3(.02,.05,.085), exp(-y*15.));
      c += vec3(1.,.52,.22)*(pow(s,10.)*.35 + pow(s,90.)*1.1) + vec3(1.,.8,.55)*smoothstep(.99955,.9998,s)*22.;
      vec2 p = v.xz/(y+.13);
      float w = fbm(p*.9 + fbm(p*.55)*1.3); float dens = smoothstep(.47,.80,w)*smoothstep(.015,.16,y);
      float edge = smoothstep(.80,.47,w);
      vec3 lit = mix(vec3(.030,.045,.072), vec3(1.0,.34,.15), clamp(pow(s*.5+.5,5.)*edge*1.2 + exp(-y*8.)*.16, 0., 1.));
      c = mix(c, lit, dens*.86);
      float cir = smoothstep(.52,.86,fbm(vec2(p.x*.55,p.y*2.3)+9.))*smoothstep(.10,.4,y); c += vec3(.42,.20,.14)*cir*.20*(.12+s);
      gl_FragColor = vec4(c, 1.);
    }`,
});

/* ---------- machines ---------- */
function craneGeometry() { // ship-to-shore gantry, sea side is -z
  const W = '#8e9ba0'; const D = '#5c686c'; const p = [];
  const add = (hex, ...a) => p.push(tint(box(...a), hex));
  for (const x of [-9, 9]) for (const z of [0, 17]) { add(W, 1.15, 30, 1.25, x, 16, z); add('#d8932a', 4.6, 1.2, 1.3, x, 1.5, z); for (const w of [-1.5, -0.5, 0.5, 1.5]) add('#20262a', 0.7, 0.8, 0.7, x + w, 0.45, z); }
  for (const z of [0, 17]) { add(W, 19, 1.5, 1.2, 0, 12, z); add(W, 19, 1.7, 1.4, 0, 31, z); }
  for (const x of [-9, 9]) { add(W, 1, 1.2, 17, x, 12, 8.5); add(W, 1, 1.3, 17, x, 31, 8.5); add(D, 0.55, 25.5, 0.55, x, 21.5, 8.5, 0, 0.73); }
  for (const x of [-3, 3]) { // boom: two girders with lattice between them
    add(W, 0.9, 1.9, 74, x, 33.6, -8); add(D, 0.18, 0.18, 74, x, 36, -8);
    for (let z = -44; z < 28; z += 3) add(D, 0.1, 1.5, 0.1, x, 35.3, z);
  }
  for (let z = -44; z < 28; z += 4) add(D, 6, 0.4, 0.4, 0, 33.2, z);
  for (const x of [-3, 3]) { add(W, 0.9, 19, 0.9, x, 43, 1); add(W, 0.7, 25, 0.7, x, 42, 9, 0, -0.72); }
  add(W, 7, 0.9, 0.9, 0, 52, 1);
  const stay = (x, y1, z1, y2, z2) => { const l = Math.hypot(y2 - y1, z2 - z1); p.push(tint(new BoxGeometry(0.2, 0.2, l).rotateX(-Math.atan2(y2 - y1, z2 - z1)).translate(x, (y1 + y2) / 2, (z1 + z2) / 2), D)); };
  for (const x of [-3, 3]) { stay(x, 52, 1, 34.6, -40); stay(x, 52, 1, 34.6, -20); stay(x, 52, 1, 34.6, 26); }
  add('#a7b0b1', 8, 4.4, 9, 0, 37, 20); add('#2c5d4a', 8.1, 0.7, 9.1, 0, 38, 20);
  for (let i = 0; i < 9; i++) add(D, 0.9, 0.12, 1.3, 9.9, 3 + i * 3.2, i % 2 ? 1 : -1); // stair landings
  for (let i = 0; i < 8; i++) add(D, 0.1, 3.8, 0.1, 10.2, 4.6 + i * 3.2, 0, 0, i % 2 ? 0.6 : -0.6);
  const g = mergeGeometries(p); const at = g.attributes.position; const n = g.attributes.normal; const uv = g.attributes.uv;
  for (let i = 0; i < at.count; i++) { const flat = Math.abs(n.getY(i)) > 0.7; uv.setXY(i, (Math.abs(n.getX(i)) > 0.7 ? at.getZ(i) : at.getX(i)) / 8, (flat ? at.getZ(i) : at.getY(i)) / 8); }
  return g;
}

function hullGeometry(len, beam, height) { // lofted, flared bow, colours by height
  const pos = []; const idx = []; const uv = []; const cols = []; const N = 64; const M = 12; const c = new Color();
  for (let i = 0; i <= N; i++) for (let s = -1; s <= 1; s += 2) for (let j = 0; j <= M; j++) {
    const t = i / N; const v = j / M; const y = v * height - 4;
    const bow = clamp((t - 0.72) / 0.28, 0, 1); const stern = clamp((0.1 - t) / 0.1, 0, 1);
    let half = (beam / 2) * (1 - Math.pow(bow, 1.7 + v * 1.5)) * (1 - stern * stern * (0.55 - v * 0.42));
    half *= 0.86 + 0.14 * Math.min(1, v * 2.2);
    const x = (t - 0.5) * len + bow * bow * v * v * 13 - bow * (1 - v) * 3; const sheer = bow * bow * 3.6 * v;
    pos.push(x, y + sheer, s * Math.max(half, 0.05)); uv.push(t, v);
    c.set(y < 0.7 ? '#6d2119' : y < 1.15 ? '#cfd3cf' : '#17584a'); cols.push(c.r, c.g, c.b);
  }
  const row = (M + 1) * 2;
  for (let i = 0; i < N; i++) for (let s = 0; s < 2; s++) for (let j = 0; j < M; j++) {
    const a = i * row + s * (M + 1) + j; const b = a + row; if (s) idx.push(a, b, a + 1, b, b + 1, a + 1); else idx.push(a, a + 1, b, b, a + 1, b + 1);
  }
  for (let i = 0; i < N; i++) { const a = i * row + M; const b = a + M + 1; idx.push(a, b, a + row, b, b + row, a + row); } // deck
  const g = new BufferGeometry(); g.setAttribute('position', new BufferAttribute(new Float32Array(pos), 3)); g.setAttribute('uv', new BufferAttribute(new Float32Array(uv), 2));
  g.setAttribute('color', new BufferAttribute(new Float32Array(cols), 3)); g.setIndex(idx); g.computeVertexNormals(); return g;
}

/* ---------- scene ---------- */
export const PAINTS = ['#0a6b47', '#a8481a', '#1a4f75', '#8f6a1c', '#12605e', '#86291f'];
const YARD = ['#0d6b48', '#a34e23', '#1c4f73', '#9a7a30', '#8b3127', '#5d676b', '#b9b5a8', '#145c5a', '#2c3e50'];

export function createPortScene(canvas, { labels, onHover, onPick, onReady, onLost }) {
  seed = 7;
  const gl = new WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
  gl.toneMapping = ACESFilmicToneMapping; gl.toneMappingExposure = 1.0;
  gl.shadowMap.enabled = true; gl.shadowMap.type = PCFShadowMap; gl.shadowMap.autoUpdate = false;
  const scene = new Scene(); const camera = new PerspectiveCamera(32, 2, 0.5, 2600);

  // sky -> background + image based light
  const skyRT = new WebGLCubeRenderTarget(1024, { type: HalfFloatType, generateMipmaps: true, minFilter: LinearMipmapLinearFilter });
  { const s = new Scene(); const dome = new Mesh(new SphereGeometry(10, 48, 32), skyMaterial()); s.add(dome); gl.toneMapping = 0; new CubeCamera(0.1, 100, skyRT).update(gl, s); gl.toneMapping = ACESFilmicToneMapping; dome.geometry.dispose(); dome.material.dispose(); }
  scene.background = skyRT.texture;
  const pm = new PMREMGenerator(gl); const env = pm.fromCubemap(skyRT.texture); pm.dispose(); scene.environment = env.texture; scene.environmentIntensity = 1.15;
  scene.fog = new FogExp2('#4a3a38', 0.0019);

  const sun = new DirectionalLight('#ff9a55', 1.7); sun.position.copy(SUN).multiplyScalar(200).setY(30); scene.add(sun);
  const key = new DirectionalLight('#ffdcb0', 1.25); key.position.set(-52, 36, -16); key.target.position.set(8, 0, 9); scene.add(key.target); key.castShadow = true; key.shadow.mapSize.set(2048, 2048);
  Object.assign(key.shadow.camera, { left: -46, right: 46, top: 40, bottom: -44, near: 5, far: 190 }); key.shadow.bias = -0.0006; key.shadow.normalBias = 0.05; key.shadow.radius = 3; scene.add(key);
  scene.add(new HemisphereLight('#5f86ad', '#2a211b', 0.3));

  // sea
  const swell = noise(256, 8, 5);
  const water = new Water(new PlaneGeometry(5200, 2600), { textureWidth: 512, textureHeight: 512, waterNormals: normalsOf(swell, 256, 5, { repeat: [1, 1] }), sunDirection: SUN, sunColor: '#ff8a45', waterColor: '#020d11', distortionScale: 3.4, fog: true, alpha: 1 });
  water.rotation.x = -Math.PI / 2; water.position.set(1500, -3.1, -1312); water.material.uniforms.size.value = 3.2; water.material.fragmentShader = water.material.fragmentShader.replace('reflectionSample + specularLight', 'reflectionSample * vec3(.50,.56,.62) + specularLight'); // harbour water is darker than the sky it mirrors
  scene.add(water);

  // quay: worn concrete with wet patches, rails and paint
  const Q = 512; const cn = noise(Q, 8, 6); const wet = noise(Q, 4, 5); const grain = noise(Q, 128, 2);
  const slab = (i) => Math.min((i % Q) % 128, 127 - ((i % Q) % 128), ((i / Q) | 0) % 128, 127 - (((i / Q) | 0) % 128));
  const pud = (i) => clamp((wet[i] - 0.575) * 16, 0, 1) * (slab(i) > 1 ? 1 : 0.4);
  const tyre = (i) => { const y = ((i / Q) | 0) % 170; return Math.max(0, 1 - Math.abs(y - 60) / 8, 1 - Math.abs(y - 89) / 8) * (0.45 + cn[i]); };
  const rep = { repeat: [30, 4.4] };
  const quayMat = new MeshStandardMaterial({
    map: pixels(Q, (i) => { let k = 56 + cn[i] * 62 + grain[i] * 34 - 22; k *= 1 - tyre(i) * 0.34; k *= 1 - pud(i) * 0.5; if (slab(i) < 2) k *= 0.45; return [k * 0.80, k * 0.88, k]; }, rep),
    roughnessMap: pixels(Q, (i) => { const v = 214 + grain[i] * 40 - pud(i) * 226; return [v, v, v]; }, { color: false, ...rep }),
    roughness: 1, metalness: 0, envMapIntensity: 0.62,
  });
  const load1k = (url, color) => { const t = new TextureLoader().load(url, () => kick()); if (color) t.colorSpace = SRGBColorSpace; t.wrapS = t.wrapT = RepeatWrapping; t.repeat.set(900 / 5.5, 130 / 5.5); t.anisotropy = 8; return t; };
  const detail = load1k(concreteUrl, true); quayMat.normalMap = load1k(concreteNormalUrl, false); quayMat.normalScale.set(0.9, 0.9);
  quayMat.onBeforeCompile = (sh) => { // photo detail on top of the large wear, joints and puddles
    sh.uniforms.detail = { value: detail };
    sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nuniform sampler2D detail;').replace('#include <map_fragment>', '#include <map_fragment>\n diffuseColor.rgb *= mix(1., dot(texture2D(detail, vNormalMapUv).rgb, vec3(.33)) * 2.7, .85);')
      .replace('#include <normal_fragment_maps>', '#include <normal_fragment_maps>\n normal = normalize(mix(nonPerturbedNormal, normal, smoothstep(.12, .7, texture2D(roughnessMap, vRoughnessMapUv).g)));');
  };
  const quay = new Mesh(new PlaneGeometry(900, 130), quayMat); quay.rotation.x = -Math.PI / 2; quay.position.set(360, 0, 53); quay.receiveShadow = true; scene.add(quay);
  const trim = [tint(box(900, 3.4, 0.9, 360, -1.72, -12.2), '#6e6a63'), tint(box(900, 0.34, 0.5, 360, 0.17, -11.6), '#c99a2e')];
  for (let x = -50; x < 330; x += 9) trim.push(tint(box(1.1, 2.6, 0.9, x, -1.5, -12.9), '#14171a'), tint(new CylinderGeometry(0.24, 0.34, 0.8, 12).translate(x + 4, 0.4, -10.6), '#1c2023'));
  for (const z of [-9.2, 7.8]) trim.push(tint(box(900, 0.05, 0.16, 360, 0.03, z), '#5a5f63'));
  for (let x = -50; x < 300; x += 7) trim.push(tint(box(3.4, 0.02, 0.16, x, 0.015, 0.6), '#d8d4c4'));
  const metal = new MeshStandardMaterial({ vertexColors: true, roughness: 0.55, metalness: 0.25 });
  const trimMesh = new Mesh(mergeGeometries(trim), metal); trimMesh.receiveShadow = true; scene.add(trimMesh);

  // containers
  const wear = paint(1024, 440, (g, w, h) => { g.fillStyle = '#e9e7e1'; g.fillRect(0, 0, w, h); dirt(g, w, h, 1.3); });
  const steel = { roughness: 0.52, metalness: 0.22, envMapIntensity: 1 };
  const g40 = containerGeometry(12.19); const g20 = containerGeometry(6.06);
  const stack = (geo, list, mat, parent = scene) => {
    const m = new InstancedMesh(geo, mat, list.length); const o = new Object3D(); const c = new Color();
    list.forEach((it, i) => { o.position.set(it[0], it[1], it[2]); o.rotation.y = it[3] || 0; o.updateMatrix(); m.setMatrixAt(i, o.matrix); m.setColorAt(i, c.set(it[4] || pick(YARD)).multiplyScalar(0.75 + rnd() * 0.45)); });
    m.castShadow = m.receiveShadow = true; m.computeBoundingSphere(); parent.add(m); return m;
  };
  const yardMat = new MeshStandardMaterial({ ...steel, map: wear });
  const ribs = normalsOf(Float32Array.from({ length: 65536 }, (_, i) => clamp(Math.abs((((i % 256) / 256) * 32) % 1 - 0.5) * 4 - 0.5, 0, 1)), 256, 1.6);
  const farGeo = new BoxGeometry(12.1, 2.56, 2.42).translate(0, 1.3, 0); const farMat = new MeshStandardMaterial({ ...steel, map: wear, normalMap: ribs });
  let yard = [];
  const pile = (x, z, hi) => { for (let k = 0; k < hi; k++) yard.push([x + (rnd() - 0.5) * 0.12, k * 2.61, z + (rnd() - 0.5) * 0.08, rnd() > 0.5 ? Math.PI : 0]); };
  for (let c = 0; c < 11; c++) for (let r = 0; r < 4; r++) pile(14 + c * 13.4 + (c > 3 ? 7 : 0), 24 + r * 2.6, 2 + ((c * 3 + r) % 4));
  stack(farGeo, yard, farMat); yard = [];
  for (let r = 0; r < 3; r++) pile(-13, 23.5 + r * 2.6, 3); // near right, frames the picture
  stack(g40, yard, yardMat);

  // the six steps: one container each, painted with its number and name
  const L = 6.06; const heroes = []; const rack = new Group(); rack.position.set(-6.2, 0, 9.4); rack.rotation.y = -1.13; rack.updateMatrixWorld(); scene.add(rack);
  labels.forEach((text, i) => {
    const map = paint(1024, 440, (g, w, h) => {
      g.fillStyle = PAINTS[i % PAINTS.length]; g.fillRect(0, 0, w, h);
      g.fillStyle = 'rgba(250,247,238,.95)'; g.textBaseline = 'middle';
      g.font = '800 250px "Be Vietnam Pro", "Segoe UI", Arial, sans-serif'; g.fillText(String(i + 1), 66, h * 0.52);
      const x = 66 + g.measureText(String(i + 1)).width + 50; let size = 128;
      const words = text.split(' '); const cut = Math.ceil(words.length / 2); const lines = words.length > 1 ? [words.slice(0, cut).join(' '), words.slice(cut).join(' ')] : [text];
      const face = () => `700 ${size}px "Be Vietnam Pro", "Segoe UI", Arial, sans-serif`; g.font = face();
      while (Math.max(...lines.map((l) => g.measureText(l).width)) > w - x - 60 && size > 40) { size -= 4; g.font = face(); }
      lines.forEach((l, k) => g.fillText(l, x, h * 0.52 + (k - (lines.length - 1) / 2) * size * 1.18));
      g.font = '600 24px "Segoe UI", Arial'; g.fillStyle = 'rgba(250,247,238,.72)'; g.fillText(`VNCU 20612${i} ${i + 3}   22G1`, w - 330, 46); g.fillText('MAX GROSS 30.480 KG', w - 330, h - 46);
      dirt(g, w, h, 0.55);
    });
    const m = new Mesh(g20, new MeshStandardMaterial({ ...steel, map, emissiveMap: map, emissive: '#ffffff', emissiveIntensity: 0.09 }));
    const col = i % 2; const row = 2 - ((i / 2) | 0);
    m.position.set((col - 0.5) * (L + 0.16), row * 2.61, 0); m.castShadow = m.receiveShadow = true; m.userData = { i, z: 0, out: 0 };
    rack.add(m); heroes.push(m);
  });
  const behind = []; for (let c = 0; c < 2; c++) for (let k = 0; k < 3; k++) behind.push([(c - 0.5) * (L + 0.16), k * 2.61, -2.62]);
  stack(g20, behind, yardMat, rack);

  // ship
  const ship = new Group(); const len = 215;
  const rust = paint(4096, 512, (g, w, h) => { // u runs stern to bow; the quay side shows it mirrored
    g.fillStyle = '#fff'; g.fillRect(0, 0, w, h); g.strokeStyle = 'rgba(0,0,0,.20)'; g.lineWidth = 1.5;
    for (let x = 0; x < w; x += 92) { g.beginPath(); g.moveTo(x, 0); g.lineTo(x, h); g.stroke(); } for (let y = 40; y < h; y += 62) { g.beginPath(); g.moveTo(0, y); g.lineTo(w, y); g.stroke(); }
    for (let k = 0; k < 4; k++) dirt(g, w, h, 1.4);
  });
  const livery = paint(4096, 512, (g, w, h) => {
    g.fillStyle = '#000'; g.fillRect(0, 0, w, h); g.translate(w, 0); g.scale(-1, 1); g.fillStyle = '#d9d6ca'; g.textBaseline = 'middle';
    g.font = '800 190px "Be Vietnam Pro", "Segoe UI", Arial'; g.fillText('LINE', 1500, h * 0.42); g.font = '700 58px "Segoe UI", Arial'; g.font = '800 120px "Be Vietnam Pro", "Segoe UI", Arial'; g.fillText('VINACORE', 300, h * 0.17);
    g.font = '700 22px "Segoe UI", Arial'; for (let k = 0; k < 7; k++) g.fillText(`${12 - k}`, 330, h * (0.56 + k * 0.055));
  });
  const hull = new Mesh(hullGeometry(len, 31, 18), new MeshStandardMaterial({ vertexColors: true, map: rust, emissiveMap: livery, emissive: '#ffffff', emissiveIntensity: 0.22, roughness: 0.42, metalness: 0.2, side: DoubleSide })); ship.add(hull);
  const lit = paint(256, 256, (g, w, h) => { g.fillStyle = '#000'; g.fillRect(0, 0, w, h); for (let y = 14; y < h; y += 32) for (let x = 8; x < w; x += 20) { if (rnd() < 0.34) continue; g.fillStyle = pick(['#ffd9a0', '#ffe9c8', '#ffc983']); g.globalAlpha = 0.35 + rnd() * 0.65; g.fillRect(x, y, 10, 11); } g.globalAlpha = 1; });
  const house = new MeshStandardMaterial({ color: '#d5d8d4', roughness: 0.6, emissiveMap: lit, emissive: '#ffd6a0', emissiveIntensity: 1.5 });
  const tower = new Mesh(new BoxGeometry(12, 23, 26), house); tower.position.set(-68, 25, 0); ship.add(tower);
  const top = new Mesh(mergeGeometries([tint(box(10, 3, 34, -67, 38, 0), '#e4e6e2'), tint(box(10.2, 1.1, 34.2, -67, 38.3, 0), '#0c1418'), tint(box(7, 13, 8, -84, 26, 0), '#0d6b48'), tint(box(7.1, 1.6, 8.1, -84, 30, 0), '#e8e6de'), tint(box(0.5, 10, 0.5, -67, 44, 0), '#dfe3e3'), tint(box(0.3, 0.3, 9, -67, 46, 0), '#dfe3e3')]), metal); ship.add(top);
  { // deck cargo: plain boxes with a rib normal map, too far away for real ribs
    const cargo = []; for (let bay = 0; bay < 11; bay++) { const x = -52 + bay * 13; const hi = 4 + ((bay * 5) % 4) - (bay > 8 ? 2 : 0); for (let r = 0; r < 11; r++) for (let k = 0; k < hi - (rnd() > 0.72 ? 1 : 0); k++) { if (r > 0 && r < 10 && k < hi - 2) continue; cargo.push([x, 14.1 + k * 2.6, -12.4 + r * 2.48]); } }
    const m = new InstancedMesh(farGeo, farMat, cargo.length); const o = new Matrix4(); const c = new Color();
    cargo.forEach((q, i) => { m.setMatrixAt(i, o.makeTranslation(q[0], q[1], q[2])); m.setColorAt(i, c.set(pick(YARD))); }); ship.add(m);
  }
  ship.rotation.y = Math.PI; ship.position.set(136, -3.1, -31.5); scene.add(ship);

  // soft contact shadow where things touch the ground
  const soft = paint(128, 128, (g) => { const q = g.createRadialGradient(64, 64, 20, 64, 64, 64); q.addColorStop(0, 'rgba(0,0,0,.86)'); q.addColorStop(0.55, 'rgba(0,0,0,.5)'); q.addColorStop(1, 'rgba(0,0,0,0)'); g.fillStyle = q; g.fillRect(0, 0, 128, 128); });
  const contact = (parent, w, d, z = 0) => { const m = new Mesh(new PlaneGeometry(w, d).rotateX(-Math.PI / 2), new MeshBasicMaterial({ map: soft, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2 })); m.position.set(0, 0.012, z); parent.add(m); };
  contact(rack, 17, 9.5, -1.2);

  const steelwork = paint(1024, 1024, (g, w, h) => {
    g.fillStyle = '#fff'; g.fillRect(0, 0, w, h); dirt(g, w, h, 1.5); g.strokeStyle = 'rgba(20,24,26,.42)'; g.lineWidth = 3;
    for (let k = 0; k < 1024; k += 256) { g.strokeRect(k, -4, 256, h + 8); g.strokeRect(-4, k, w + 8, 256); g.fillStyle = 'rgba(30,30,30,.5)'; for (let b = 14; b < 1024; b += 32) { g.beginPath(); g.arc(k + 12, b, 3, 0, 7); g.arc(b, k + 12, 3, 0, 7); g.fill(); } }
  }, { repeat: [1, 1] });
  const craneMat = new MeshStandardMaterial({ vertexColors: true, map: steelwork, roughness: 0.58, metalness: 0.3 });

  // cranes; the first one keeps working
  const cg = craneGeometry(); const cranes = [[62, -9.2], [104, -9.2], [150, -9.2], [205, -9.2]].map(([x, z]) => { const m = new Mesh(cg, craneMat); m.position.set(x, 0, z); m.castShadow = true; scene.add(m); return m; });
  const trolley = new Group(); trolley.add(new Mesh(mergeGeometries([tint(box(5, 1.6, 4, 0, 32, 0), '#d8932a'), tint(box(2.2, 2.4, 2.2, 3.4, 30.2, 0), '#dfe5e6')]), metal));
  const cables = new Mesh(mergeGeometries([[-2, -0.8], [2, -0.8], [-2, 0.8], [2, 0.8]].map(([x, z]) => box(0.07, 1, 0.07, x, -0.5, z))), new MeshBasicMaterial({ color: '#15191c' })); cables.position.y = 31.4;
  const load = new Mesh(g40, new MeshStandardMaterial({ ...steel, map: wear, color: '#c9622a' })); const spreader = new Mesh(tint(box(12.2, 0.5, 2.3, 0, 2.9, 0), '#d8932a'), metal); load.add(spreader); load.rotation.y = 0;
  trolley.add(cables, load); trolley.position.x = 62; scene.add(trolley);

  // truck on the quay road
  const truck = new Group(); const soften = (w, h, d, x, y, z, rad, hex) => tint(new RoundedBoxGeometry(w, h, d, 3, rad).translate(x, y, z), hex);
  const tp = [soften(2.2, 2.5, 2.46, 8.1, 2.15, 0, 0.2, '#b9402c'), soften(1.7, 0.6, 2.2, 7.8, 3.55, 0, 0.24, '#a83826'), soften(0.5, 0.62, 2.5, 9.15, 0.72, 0, 0.12, '#2a2f32'), // cab, roof fairing, bumper
    soften(0.1, 0.95, 2.14, 9.2, 2.72, 0, 0.04, '#0a1014'), soften(1.05, 0.72, 2.5, 8.35, 2.7, 0, 0.05, '#0a1014'), soften(0.12, 0.16, 2.3, 9.3, 3.3, 0, 0.05, '#2a2f32'), // glass, visor
    tint(box(14.5, 0.35, 1.1, 1.2, 1, 0), '#22282b'), tint(box(1.4, 0.7, 2.3, 5.9, 0.95, 0), '#7d878a')];
  for (let k = 0; k < 5; k++) tp.push(tint(box(0.06, 0.07, 1.5, 9.22, 1.25 + k * 0.17, 0), '#cfd5d6')); // grille
  for (const z of [-1, 1]) tp.push(soften(0.16, 0.62, 0.22, 8.95, 2.6, z * 1.48, 0.05, '#15191b'), tint(box(0.06, 0.05, 0.3, 8.95, 2.95, z * 1.32), '#15191b'), soften(0.08, 0.24, 0.46, 9.4, 0.8, z * 0.88, 0.03, '#fff3d8'), tint(new CylinderGeometry(0.07, 0.07, 1.9, 10).translate(6.8, 3, z * 0.95), '#c3cacb'));
  for (const x of [8, 4.6, 3.4, -3.6, -4.8]) for (const z of [-1.05, 1.05]) tp.push(tint(new CylinderGeometry(0.5, 0.5, 0.34, 18).rotateX(Math.PI / 2).translate(x, 0.5, z), '#101315'));
  const truckBody = new Mesh(mergeGeometries(tp.map((g) => (g.index ? g.toNonIndexed() : g))), metal); const truckBox = new Mesh(g40, new MeshStandardMaterial({ ...steel, map: wear, color: '#16706d' })); truckBox.position.set(0.4, 1.2, 0); truck.add(truckBody, truckBox); contact(truck, 22, 5); truck.position.z = -2.6; truck.rotation.y = Math.PI; scene.add(truck);

  // lamps and glow
  const glowMap = paint(128, 128, (g) => { const r = g.createRadialGradient(64, 64, 0, 64, 64, 64); r.addColorStop(0, 'rgba(255,255,255,1)'); r.addColorStop(0.12, 'rgba(255,240,215,.75)'); r.addColorStop(0.4, 'rgba(255,205,140,.16)'); r.addColorStop(1, 'rgba(255,190,120,0)'); g.fillStyle = r; g.fillRect(0, 0, 128, 128); });
  const lamp = (x, y, z, s, color = '#ffd9a6', parent = scene) => { const sp = new Sprite(new SpriteMaterial({ map: glowMap, color, blending: AdditiveBlending, depthWrite: false, fog: false })); sp.position.set(x, y, z); sp.scale.setScalar(s); parent.add(sp); return sp; };
  const fixed = { position: [], color: [], size: [] }; // lamps that never move: one draw call for all of them
  const bulb = (x, y, z, size, color = '#ffd9a6', at = { x: 0, z: 0 }) => { fixed.position.push(x + at.x, y, z + at.z); new Color(color).toArray(fixed.color, fixed.color.length); fixed.size.push(size); };
  for (const c of cranes.map((m) => m.position)) { for (const z of [-34, -18, -4, 12]) for (const x of [-3, 3]) bulb(x, 32.3, z, 3.4, '#fff0d4', c); bulb(0, 53, 1, 3, '#ff4b36', c); for (const x of [-9, 9]) bulb(x, 13, 18, 3.2, '#ffe2b4', c); }
  lamp(-59, 40.5, 0, 5, '#ffe9c8', ship); lamp(-67, 49.4, 0, 3, '#ff4b36', ship); lamp(9.6, 0.8, 0.88, 1.9, '#fff4dc', truck); lamp(9.6, 0.8, -0.88, 1.9, '#fff4dc', truck);
  for (let i = 0; i < 46; i++) bulb(150 + i * 17 + rnd() * 10, 1 + rnd() * 9, -760 + i * 5 + rnd() * 40, 5 + rnd() * 5, pick(['#ffcf94', '#ffb36b', '#d9ecff']));
  const bulbs = new BufferGeometry(); for (const [k, n] of [['position', 3], ['color', 3], ['size', 1]]) bulbs.setAttribute(k, new BufferAttribute(new Float32Array(fixed[k]), n));
  const bulbMat = new ShaderMaterial({ uniforms: { map: { value: glowMap }, h: { value: 800 } }, transparent: true, depthWrite: false, blending: AdditiveBlending,
    vertexShader: 'attribute float size; attribute vec3 color; varying vec3 c; uniform float h; void main(){ c = color; vec4 p = modelViewMatrix*vec4(position,1.); gl_Position = projectionMatrix*p; gl_PointSize = size*h*projectionMatrix[1][1]*.5/-p.z; }',
    fragmentShader: 'uniform sampler2D map; varying vec3 c; void main(){ vec4 t = texture2D(map, gl_PointCoord); gl_FragColor = vec4(t.rgb*c*t.a, t.a); }' });
  const bulbMesh = new Points(bulbs, bulbMat); bulbMesh.frustumCulled = false; scene.add(bulbMesh);
  const mirror = water.onBeforeRender; let tick = 0; let lite = false; // the reflection is a second full drawing: every 2nd frame, every 6th on a weak machine
  water.onBeforeRender = (...a) => { if (tick % (lite ? 6 : 2) === 0) mirror.apply(water, a); };
  { const hills = []; for (let i = 0; i < 26; i++) hills.push(tint(new SphereGeometry(1, 14, 8).scale(70 + rnd() * 90, 9 + rnd() * 26, 20).translate(-100 + i * 62, -4, -1080 + i * 22 + rnd() * 60), '#1b2a33')); scene.add(new Mesh(mergeGeometries(hills), new MeshStandardMaterial({ vertexColors: true, roughness: 1 }))); }

  for (const [x, z] of [[4, -4], [50, 2]]) { const f = new SpotLight('#ffc98a', 2600, 90, 0.62, 0.9, 1.75); f.position.set(x + 6, 31, z); f.target.position.set(x - 4, 0, z); scene.add(f, f.target); }
  lamp(SUN.x * 900, 34, SUN.z * 900, 420, '#8f3a14'); lamp(SUN.x * 900, 44, SUN.z * 900, 120, '#ffb070');

  // searchlight that follows the mouse
  const mast = new Vector3(-29, 21, 25); const beam = new SpotLight('#fff1d6', 4300, 120, 0.2, 0.65, 1.7); beam.position.copy(mast); scene.add(beam, beam.target);
  const cone = new Mesh(new ConeGeometry(1, 1, 40, 1, true).translate(0, -0.5, 0).rotateX(-Math.PI / 2), new ShaderMaterial({ transparent: true, depthWrite: false, blending: AdditiveBlending, side: DoubleSide, vertexShader: 'varying float k; varying vec3 n; varying vec3 e; void main(){ k = position.z; vec4 p = modelViewMatrix*vec4(position,1.); n = normalize(normalMatrix*normal); e = normalize(-p.xyz); gl_Position = projectionMatrix*p; }', fragmentShader: 'varying float k; varying vec3 n; varying vec3 e; void main(){ float a = pow(abs(dot(normalize(n),normalize(e))),2.2)*pow(1.-abs(k),1.5)*.13; gl_FragColor = vec4(1.,.9,.72,1.)*a; }' })); cone.position.copy(mast); scene.add(cone);

  /* ---------- camera, mouse, loop ---------- */
  const YAW = 0.35; const fwd = new Vector3(Math.cos(YAW), 0, -Math.sin(YAW)); const side = new Vector3(Math.sin(YAW), 0, Math.cos(YAW)); const eye = new Vector3(-40, 4.6, 13.5); const look = eye.clone().addScaledVector(fwd, 40).setY(7.6); const cur = { x: 0, y: 0 }; const aim = new Vector3(-7, 4, 9); const aimTo = aim.clone();
  const ray = new Raycaster(); const ndc = new Vector2(); const wall = new Plane().setFromNormalAndCoplanarPoint(new Vector3(0, 0, 1).applyQuaternion(rack.quaternion), rack.position); const floor = new Plane(new Vector3(0, 1, 0), 0);
  let level = 'on'; let mouseAt = -1e9; let hover = -1; let forced = -1; let raf = 0; let visible = true; let last = 0; let ratio = 1; let slow = 0; let start = 0; let ready = false; let compiled = false; let frozen = false;
  const size = () => {
    const w = canvas.clientWidth; const h = canvas.clientHeight; if (!w || !h) return;
    gl.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5) * ratio); gl.setSize(w, h, false); bulbMat.uniforms.h.value = gl.domElement.height; camera.aspect = w / h;
    const tall = w < 820; camera.fov = tall ? 48 : 31;
    camera.clearViewOffset(); // the text sits on the left (desktop) or on top (phone); shift the picture, do not squeeze it
    if (tall) camera.setViewOffset(w, h, projectX(w, h), -h * 0.2, w, h);
    camera.updateProjectionMatrix(); kick();
  };
  const projectX = (w, h) => { camera.position.copy(eye); camera.lookAt(look); camera.updateProjectionMatrix(); camera.updateMatrixWorld(); return (rack.position.clone().setY(4).project(camera).x * 0.5 + 0.5) * w - w / 2; };
  const setHover = (i) => { if (i === hover) return; hover = i; canvas.style.cursor = i < 0 ? '' : 'pointer'; onHover?.(i); };

  function step(now, dt, moving) {
    const t = (now - start) / 1000; const live = now - mouseAt < 4000; const e = (r) => 1 - Math.pow(1 - r, dt);
    const tx = live ? ndc.x : Math.sin(t * 0.22) * 0.55; const ty = live ? ndc.y : Math.cos(t * 0.17) * 0.35;
    cur.x += (tx - cur.x) * e(0.055); cur.y += (ty - cur.y) * e(0.055);
    const sway = level === 'on' ? 1 : 0.35;
    camera.position.copy(eye).addScaledVector(side, cur.x * 3 * sway); camera.position.y += cur.y * 1.3 * sway; camera.lookAt(look.x + side.x * cur.x * 0.8 * sway, look.y + cur.y * 0.3 * sway, look.z + side.z * cur.x * 0.8 * sway); camera.updateMatrixWorld();
    if (live) {
      ray.setFromCamera(ndc, camera); const hit = ray.intersectObjects(heroes, false)[0]; setHover(hit ? hit.object.userData.i : -1);
      if (hit) aimTo.copy(hit.point); else if (!(ray.ray.direction.y < -0.02 && ray.ray.intersectPlane(floor, aimTo) && aimTo.z > -11 && aimTo.x < 70)) ray.ray.intersectPlane(wall, aimTo);
      aimTo.x = clamp(aimTo.x, -30, 70); aimTo.y = clamp(aimTo.y, 0, 34); aimTo.z = clamp(aimTo.z, -40, 30);
    } else { setHover(-1); aimTo.copy(rack.position).addScaledVector(side, Math.sin(t * 0.3) * 8).setY(3.8 + Math.sin(t * 0.47) * 2.4); }
    aim.lerp(aimTo, e(0.12)); beam.target.position.copy(aim); beam.target.updateMatrixWorld(); cone.lookAt(aim); { const d = mast.distanceTo(aim); const r = d * Math.tan(0.17); cone.scale.set(r, r, d); }
    const open = forced >= 0 ? forced : hover; let shadow = false;
    for (const m of heroes) { const to = m.userData.i === open ? 1 : 0; const was = m.userData.out; m.userData.out += (to - was) * e(0.13); if (Math.abs(m.userData.out - was) > 0.0008) { shadow = true; m.position.z = m.userData.z + m.userData.out * 1.9; m.material.emissiveIntensity = 0.09 + m.userData.out * 0.25; } }
    if (moving) {
      water.material.uniforms.time.value = t * 0.55; ship.position.y = -3.1 + Math.sin(t * 0.5) * 0.16; ship.rotation.x = Math.sin(t * 0.37) * 0.0035;
      const c = (t / 34) % 1; const go = c < 0.35 ? c / 0.35 : c < 0.5 ? 1 : c < 0.85 ? 1 - (c - 0.5) / 0.35 : 0; const s = go * go * (3 - 2 * go); const drop = c < 0.5 ? clamp((c - 0.35) / 0.12, 0, 1) : clamp((c - 0.86) / 0.13, 0, 1);
      trolley.position.z = -2 - s * 32; const down = 9 + Math.sin(drop * Math.PI) * 5; cables.scale.y = down - 3; load.position.y = 31.4 - down;
      truck.position.x = 190 - ((t * 7.5 + 70) % 260); scene.backgroundRotation.y = Math.sin(t * 0.004) * 0.05;
    }
    if (shadow) gl.shadowMap.needsUpdate = true;
  }
  function frame(now) {
    raf = 0; const gap = now - last; last = now; if (!start) start = now;
    const dt = clamp(gap / 16.7, 0.2, 4); tick += 1; if (tick % 30 === 0) lite = document.documentElement.hasAttribute('data-vm-lite'); step(now, dt, true); gl.render(scene, camera);
    if (!ready) { ready = true; onReady?.(); }
    // weak GPU: fewer pixels first, then hold the last picture until the mouse moves
    if (gap < 200) slow += (gap > 42 ? 1 : -0.6); slow = clamp(slow, 0, 60);
    if (slow > 40) { slow = 0; if (ratio > 0.6) { ratio *= 0.8; size(); } else frozen = true; }
    if (visible && level !== 'off' && (!frozen || now - mouseAt < 1500)) raf = requestAnimationFrame(frame);
  }
  function kick() { if (!raf && visible && compiled) { last = performance.now(); raf = requestAnimationFrame(frame); } }

  const onMove = (e) => { const r = canvas.getBoundingClientRect(); const x = e.clientX - r.left; const y = e.clientY - r.top; if (x < 0 || y < 0 || x > r.width || y > r.height) { mouseAt = -1e9; return; } ndc.set((x / r.width) * 2 - 1, 1 - (y / r.height) * 2); mouseAt = performance.now(); if (level !== 'off') kick(); };
  const onClick = (e) => { onMove(e); ray.setFromCamera(ndc, camera); const hit = ray.intersectObjects(heroes, false)[0]; if (hit) onPick?.(hit.object.userData.i); };
  const onHidden = () => { visible = !document.hidden && onScreen; if (visible) kick(); };
  let onScreen = true; const io = new IntersectionObserver(([en]) => { onScreen = en.isIntersecting; onHidden(); }); io.observe(canvas);
  const ro = new ResizeObserver(size); ro.observe(canvas);
  window.addEventListener('pointermove', onMove, { passive: true }); canvas.addEventListener('click', onClick); canvas.addEventListener('webglcontextlost', onLost); document.addEventListener('visibilitychange', onHidden);
  gl.shadowMap.needsUpdate = true; size();
  gl.compileAsync(scene, camera).then(() => { compiled = true; kick(); }); // shaders build in the background, the page stays responsive

  return {
    info: () => ({ calls: gl.info.render.calls, triangles: gl.info.render.triangles, ratio, frozen, hover }),
    setLevel(v) { level = v; kick(); },
    focus(i) { forced = i; kick(); },
    stop() {
      cancelAnimationFrame(raf); visible = false; io.disconnect(); ro.disconnect(); detail.dispose(); window.removeEventListener('pointermove', onMove); canvas.removeEventListener('click', onClick); document.removeEventListener('visibilitychange', onHidden);
      scene.traverse((o) => { o.geometry?.dispose(); for (const m of [o.material].flat().filter(Boolean)) { for (const v of Object.values(m)) if (v?.isTexture) v.dispose(); m.dispose(); } o.dispose?.(); }); skyRT.dispose(); env.dispose(); gl.dispose();
    },
  };
}
