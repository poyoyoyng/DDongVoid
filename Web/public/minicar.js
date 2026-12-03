import {
  DOWN, LEFT, RIGHT, UP, advanceLaps, bumpCars, cars, countdownTicks, drive, formatLap, formatTime, gridSlot, makeCar,
  makeRace, mapIndex, maps, raceDistance, raceLaps, raceTicks, setInput, soloLaps, stepRace, tickRate,
} from './minicar-model.js';
import { lapTable, raceMarkup } from './minicar-view.js';
import { paintCarBody } from './minicar-art.js';

const W = 960, H = 600;
// On a small screen the canvas is shrunk, so the overlay is drawn larger on a narrower virtual screen.
let hudW = W, hudH = H;
function startHud(ctx) {
  const shown = ctx.canvas.clientWidth || W;
  const scale = Math.min(1.8, Math.max(1, 560 / shown));
  hudW = W / scale;
  hudH = H / scale;
  ctx.setTransform(scale, 0, 0, scale, 0, 0);
}
// The camera comes closer on a small screen so the cars stay big enough to drive.
const followZoom = canvas => (canvas.clientWidth && canvas.clientWidth < 600 ? 1.35 : .9);
const tickMs = 1000 / tickRate;
const keyBits = { ArrowUp: UP, KeyW: UP, ArrowDown: DOWN, KeyS: DOWN, ArrowLeft: LEFT, KeyA: LEFT, ArrowRight: RIGHT, KeyD: RIGHT };
// A position goes to the other players every third tick (20 times a second).
const sendEvery = 3;

function seeded(seed) {
  return () => {
    seed = (seed + 0x6D2B79F5) | 0;
    let value = Math.imul(seed ^ seed >>> 15, 1 | seed);
    value ^= value + Math.imul(value ^ value >>> 7, 61 | value);
    return ((value ^ value >>> 14) >>> 0) / 4294967296;
  };
}

// Paths and scenery are made once per track.
const sceneryCache = new Map();
function scenery(track) {
  if (sceneryCache.has(track.id)) return sceneryCache.get(track.id);
  const centre = new Path2D();
  track.xs.forEach((x, index) => index ? centre.lineTo(x, track.ys[index]) : centre.moveTo(x, track.ys[index]));
  centre.closePath();
  const pad = track.half + 260;
  const bounds = {
    minX: Math.min(...track.xs) - pad, minY: Math.min(...track.ys) - pad,
    maxX: Math.max(...track.xs) + pad, maxY: Math.max(...track.ys) + pad,
  };
  // Scenery off the road, the same every time: a park, a forest or a harbour town.
  const random = seeded(track.length | 0);
  const theme = themes[track.theme];
  const water = track.water && { x: track.water[0], y: track.water[1], w: track.water[2], h: track.water[3] };
  const inWater = (x, y, margin) => water && x > water.x - margin && x < water.x + water.w + margin &&
    y > water.y - margin && y < water.y + water.h + margin;
  const props = [];
  for (let tries = 0; tries < theme.count * 8 && props.length < theme.count; tries++) {
    const x = bounds.minX + random() * (bounds.maxX - bounds.minX), y = bounds.minY + random() * (bounds.maxY - bounds.minY);
    const roll = random();
    const kind = theme.kinds.find(([, share]) => roll < share)[0];
    const size = kind === 'building' || kind === 'tower' ? 34 + random() * 34 : 12 + random() * 22;
    let clear = Infinity;
    for (let index = 0; index < track.count; index += 3) clear = Math.min(clear, (track.xs[index] - x) ** 2 + (track.ys[index] - y) ** 2);
    if (Math.sqrt(clear) < track.half + 28 + size * (kind === 'building' || kind === 'tower' ? 1.45 : 1) || inWater(x, y, size)) continue;
    props.push({ x, y, size, kind, tint: random() });
  }
  const boats = water ? Array.from({ length: 7 }, () => ({
    x: water.x + 50 + random() * (water.w - 100), y: water.y + 40 + random() * (water.h - 80), turn: random() * 3, size: .7 + random() * .6,
  })) : [];
  const entry = { centre, bounds, props, water, boats };
  sceneryCache.set(track.id, entry);
  return entry;
}

const flowerColors = ['#ff8fb1', '#ffe066', '#ffffff', '#b9a6ff'];
const buildingColors = ['#f6d6b8', '#f3e6c8', '#e9c9d3', '#cfe0ee', '#f4efe6', '#e7d0a8'];
// Each kind of scenery comes up while the roll is under its share.
const themes = {
  park: { count: 140, kinds: [['tree', .55], ['flower', 1]] },
  forest: { count: 260, kinds: [['pine', .78], ['tree', .9], ['rock', 1]] },
  city: { count: 120, kinds: [['building', .62], ['palm', 1]] },
  night: { count: 150, kinds: [['tower', .6], ['lamp', 1]] },
};
const towerColors = ['#2b3149', '#353c5a', '#3d3456', '#283a4a'];

function paintProp(ctx, prop) {
  const { x, y, size } = prop;
  if (prop.kind === 'tree' || prop.kind === 'pine') {
    const pine = prop.kind === 'pine';
    ctx.fillStyle = '#1f2b5c22';
    ctx.beginPath(); ctx.ellipse(x + 6, y + 8, size, size * .8, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = pine ? (prop.tint < .5 ? '#2f6f42' : '#2a6139') : prop.tint < .5 ? '#3f9a55' : '#4fae5f';
    ctx.beginPath(); ctx.arc(x, y, size, 0, Math.PI * 2); ctx.fill();
    if (pine) {
      ctx.fillStyle = '#3b8150';
      ctx.beginPath(); ctx.arc(x - size * .15, y - size * .15, size * .62, 0, Math.PI * 2); ctx.fill();
    }
    ctx.fillStyle = '#ffffff2a';
    ctx.beginPath(); ctx.arc(x - size * .3, y - size * .3, size * (pine ? .28 : .45), 0, Math.PI * 2); ctx.fill();
  } else if (prop.kind === 'rock') {
    ctx.fillStyle = '#1f2b5c22';
    ctx.beginPath(); ctx.ellipse(x + 4, y + 5, size * .8, size * .55, .3, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#9aa1ad';
    ctx.beginPath(); ctx.ellipse(x, y, size * .8, size * .55, .3, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#c3c8d0';
    ctx.beginPath(); ctx.ellipse(x - size * .2, y - size * .15, size * .35, size * .22, .3, 0, Math.PI * 2); ctx.fill();
  } else if (prop.kind === 'building') {
    const w = size * 2, h = size * 1.6;
    ctx.fillStyle = '#1f2b5c33';
    ctx.fillRect(x - w / 2 + 8, y - h / 2 + 10, w, h);
    ctx.fillStyle = buildingColors[Math.floor(prop.tint * buildingColors.length)];
    ctx.fillRect(x - w / 2, y - h / 2, w, h);
    ctx.strokeStyle = prop.tint < .5 ? '#c96f4a' : '#8a6a5a';
    ctx.lineWidth = 5;
    ctx.strokeRect(x - w / 2 + 2.5, y - h / 2 + 2.5, w - 5, h - 5);
    ctx.fillStyle = '#7fb3d8aa';
    for (let row = y - h / 2 + 12; row < y + h / 2 - 12; row += 16) {
      for (let column = x - w / 2 + 12; column < x + w / 2 - 12; column += 16) ctx.fillRect(column, row, 7, 7);
    }
  } else if (prop.kind === 'tower') {
    // A building at night: dark, with some windows lit.
    const w = size * 2, h = size * 1.6;
    ctx.fillStyle = '#0b0f1a66';
    ctx.fillRect(x - w / 2 + 8, y - h / 2 + 10, w, h);
    ctx.fillStyle = towerColors[Math.floor(prop.tint * towerColors.length)];
    ctx.fillRect(x - w / 2, y - h / 2, w, h);
    ctx.strokeStyle = '#4a5275';
    ctx.lineWidth = 3;
    ctx.strokeRect(x - w / 2 + 1.5, y - h / 2 + 1.5, w - 3, h - 3);
    let lit = Math.floor(prop.tint * 97);
    for (let row = y - h / 2 + 12; row < y + h / 2 - 12; row += 16) {
      for (let column = x - w / 2 + 12; column < x + w / 2 - 12; column += 16) {
        lit = (lit * 37 + 11) % 101;
        ctx.fillStyle = lit % 3 ? '#ffd86bdd' : '#1c2133';
        ctx.fillRect(column, row, 7, 7);
      }
    }
  } else if (prop.kind === 'lamp') {
    // A street lamp: a pool of warm light around a post.
    ctx.fillStyle = '#ffd86b1f';
    ctx.beginPath(); ctx.arc(x, y, size * 1.5, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#ffd86b33';
    ctx.beginPath(); ctx.arc(x, y, size * .8, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#fff3c4';
    ctx.beginPath(); ctx.arc(x, y, 4, 0, Math.PI * 2); ctx.fill();
  } else if (prop.kind === 'palm') {
    ctx.fillStyle = '#1f2b5c22';
    ctx.beginPath(); ctx.arc(x + 5, y + 6, size * .8, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#3f9a55';
    for (let leaf = 0; leaf < 6; leaf++) {
      const angle = leaf * 1.047 + prop.tint;
      ctx.beginPath(); ctx.ellipse(x + Math.cos(angle) * size * .45, y + Math.sin(angle) * size * .45, size * .5, size * .16, angle, 0, Math.PI * 2); ctx.fill();
    }
    ctx.fillStyle = '#8a6a3a';
    ctx.beginPath(); ctx.arc(x, y, size * .16, 0, Math.PI * 2); ctx.fill();
  } else {
    ctx.fillStyle = flowerColors[Math.floor(prop.tint * flowerColors.length)];
    for (let petal = 0; petal < 5; petal++) {
      const angle = petal * 1.2566;
      ctx.beginPath(); ctx.arc(x + Math.cos(angle) * 5, y + Math.sin(angle) * 5, 4, 0, Math.PI * 2); ctx.fill();
    }
    ctx.fillStyle = '#ffb703';
    ctx.beginPath(); ctx.arc(x, y, 3, 0, Math.PI * 2); ctx.fill();
  }
}

// The harbour: water inside a quay, with a few boats moored in it.
function paintWater(ctx, water, boats) {
  ctx.fillStyle = '#e9e2cf';
  ctx.beginPath(); ctx.roundRect(water.x - 14, water.y - 14, water.w + 28, water.h + 28, 40); ctx.fill();
  ctx.fillStyle = '#4fa8dc';
  ctx.beginPath(); ctx.roundRect(water.x, water.y, water.w, water.h, 30); ctx.fill();
  ctx.strokeStyle = '#ffffff33';
  ctx.lineWidth = 3;
  for (let row = water.y + 40; row < water.y + water.h - 20; row += 46) {
    ctx.beginPath();
    for (let column = water.x + 30; column < water.x + water.w - 30; column += 60) {
      ctx.moveTo(column, row); ctx.quadraticCurveTo(column + 15, row - 8, column + 30, row);
    }
    ctx.stroke();
  }
  for (const boat of boats) {
    ctx.save();
    ctx.translate(boat.x, boat.y);
    ctx.rotate(boat.turn);
    ctx.scale(boat.size, boat.size);
    ctx.fillStyle = '#1f2b5c33';
    ctx.beginPath(); ctx.ellipse(4, 5, 34, 12, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.beginPath(); ctx.ellipse(0, 0, 34, 12, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#cfe6f5';
    ctx.beginPath(); ctx.ellipse(-4, 0, 14, 6, 0, 0, Math.PI * 2); ctx.fill();
    ctx.restore();
  }
}

function paintTrack(ctx, track, view) {
  const { centre, props, water, boats } = scenery(track);
  ctx.fillStyle = track.ground;
  ctx.fillRect(view.left, view.top, view.right - view.left, view.bottom - view.top);
  if (water) paintWater(ctx, water, boats);
  for (const prop of props) {
    const reach = prop.size * 2;
    if (prop.x < view.left - reach || prop.x > view.right + reach || prop.y < view.top - reach || prop.y > view.bottom + reach) continue;
    paintProp(ctx, prop);
  }
  ctx.lineJoin = 'round';
  ctx.lineCap = 'round';
  ctx.strokeStyle = '#2b3047';
  ctx.lineWidth = track.half * 2 + 22;
  ctx.stroke(centre);
  // Curbs: a red and white dashed band wider than the road shows along both edges.
  ctx.strokeStyle = '#ffffff';
  ctx.lineWidth = track.half * 2 + 10;
  ctx.stroke(centre);
  ctx.setLineDash([22, 22]);
  ctx.strokeStyle = '#ef476f';
  ctx.stroke(centre);
  ctx.setLineDash([]);
  ctx.strokeStyle = track.road;
  ctx.lineWidth = track.half * 2;
  ctx.stroke(centre);
  ctx.setLineDash([26, 28]);
  ctx.strokeStyle = '#ffffff55';
  ctx.lineWidth = 3;
  ctx.stroke(centre);
  ctx.setLineDash([]);
  // Start line: a chequered band across the road, and the grid boxes behind it.
  const ux = track.ux[0], uy = track.uy[0];
  ctx.save();
  ctx.translate(track.xs[0], track.ys[0]);
  ctx.rotate(Math.atan2(uy, ux));
  const cell = 10;
  for (let row = 0; row < 2; row++) {
    for (let column = -Math.ceil(track.half / cell); column < Math.ceil(track.half / cell); column++) {
      ctx.fillStyle = (row + column) % 2 ? '#ffffff' : '#1d2033';
      ctx.fillRect(row * cell - cell, Math.max(-track.half, column * cell), cell, Math.min(cell, track.half - column * cell));
    }
  }
  ctx.restore();
  ctx.strokeStyle = '#ffffff88';
  ctx.lineWidth = 2;
  for (let slot = 0; slot < 8; slot++) {
    const spot = gridSlot(track, slot);
    ctx.save();
    ctx.translate(spot.x, spot.y);
    ctx.rotate(spot.h);
    ctx.beginPath(); ctx.moveTo(22, -13); ctx.lineTo(22, 13); ctx.moveTo(22, -13); ctx.lineTo(4, -13); ctx.moveTo(22, 13); ctx.lineTo(4, 13); ctx.stroke();
    ctx.restore();
  }
  for (const obstacle of track.obstacles) {
    ctx.fillStyle = '#1f2b5c33';
    ctx.beginPath(); ctx.arc(obstacle.x + 4, obstacle.y + 5, obstacle.r, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#23252f';
    ctx.beginPath(); ctx.arc(obstacle.x, obstacle.y, obstacle.r, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = '#ff9a3c';
    ctx.lineWidth = 4;
    ctx.beginPath(); ctx.arc(obstacle.x, obstacle.y, obstacle.r * .62, 0, Math.PI * 2); ctx.stroke();
    ctx.fillStyle = '#555a6e';
    ctx.beginPath(); ctx.arc(obstacle.x, obstacle.y, obstacle.r * .3, 0, Math.PI * 2); ctx.fill();
  }
}

// size enlarges the car (and its label) when the whole track is on screen.
function paintCar(ctx, car, index, { label, mine, faded, size = 1 } = {}) {
  ctx.save();
  ctx.globalAlpha = faded ? .55 : 1;
  ctx.translate(car.x, car.y);
  ctx.rotate(car.h);
  ctx.scale(size, size);
  paintCarBody(ctx, index, { moving: car.vx * car.vx + car.vy * car.vy > 60 * 60, time: performance.now() });
  ctx.restore();
  if (car.hit > 0 && car.impact > .25) {
    ctx.fillStyle = '#ffd166';
    for (let spark = 0; spark < 4; spark++) {
      const angle = spark * 1.7 + car.hit;
      ctx.beginPath(); ctx.arc(car.x + Math.cos(angle) * (16 - car.hit), car.y + Math.sin(angle) * (16 - car.hit), 2.5, 0, Math.PI * 2); ctx.fill();
    }
  }
  if (label) {
    ctx.font = `800 ${13 * size}px "Malgun Gothic", sans-serif`;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'bottom';
    ctx.lineWidth = 4 * size;
    ctx.strokeStyle = '#1f2b5ccc';
    ctx.strokeText(label, car.x, car.y - 18 * size);
    ctx.fillStyle = mine ? '#ffd84d' : '#ffffff';
    ctx.fillText(label, car.x, car.y - 18 * size);
  }
}

function hudText(ctx, text, x, y, { size = 16, color = '#ffffff', align = 'left', weight = 800, outline = true } = {}) {
  ctx.font = `${weight} ${size}px "Malgun Gothic", sans-serif`;
  ctx.textAlign = align;
  ctx.textBaseline = 'middle';
  ctx.lineJoin = 'round';
  ctx.lineWidth = Math.max(3, size / 5);
  ctx.strokeStyle = '#1f2b5cdd';
  if (outline) ctx.strokeText(text, x, y);
  ctx.fillStyle = color;
  ctx.fillText(text, x, y);
}

// The minimap is at most this wide and this tall, keeping the track's shape.
const minimapLimit = { width: 200, height: 170 };
const minimapScale = track => {
  const { bounds } = scenery(track);
  return Math.min(minimapLimit.width / (bounds.maxX - bounds.minX), minimapLimit.height / (bounds.maxY - bounds.minY));
};
const minimapSize = track => {
  const { bounds } = scenery(track);
  const scale = minimapScale(track);
  return { width: (bounds.maxX - bounds.minX) * scale, height: (bounds.maxY - bounds.minY) * scale };
};

// The whole track small, every car a dot with its place in it (mine ringed in white), drawn from the last one up.
function paintMinimap(ctx, track, dots, left, top) {
  const { bounds, centre } = scenery(track);
  const scale = minimapScale(track);
  const { width, height } = minimapSize(track);
  ctx.fillStyle = '#1f2b5c99';
  ctx.beginPath(); ctx.roundRect(left, top, width + 12, height + 12, 12); ctx.fill();
  ctx.save();
  ctx.translate(left + 6 - bounds.minX * scale, top + 6 - bounds.minY * scale);
  ctx.scale(scale, scale);
  ctx.strokeStyle = '#ffffffaa';
  ctx.lineWidth = track.half * 1.2;
  ctx.lineJoin = 'round';
  ctx.stroke(centre);
  ctx.restore();
  // The start line.
  ctx.fillStyle = '#ffffff';
  ctx.fillRect(left + 6 + (track.xs[0] - bounds.minX) * scale - 1.5, top + 6 + (track.ys[0] - bounds.minY) * scale - 5, 3, 10);
  for (const dot of [...dots].reverse()) {
    const x = left + 6 + (dot.x - bounds.minX) * scale, y = top + 6 + (dot.y - bounds.minY) * scale;
    ctx.fillStyle = dot.color;
    ctx.strokeStyle = dot.mine ? '#ffffff' : '#1f2b5c';
    ctx.lineWidth = dot.mine ? 2.5 : 1.5;
    ctx.beginPath(); ctx.arc(x, y, 7.5, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
    if (dot.label) hudText(ctx, dot.label, x, y + .5, { size: 10, align: 'center', color: '#1f2b5c', outline: false, weight: 900 });
  }
}

// "비켜 슈발!" pops up beside a car for a second after it passes someone.
const bubbleMs = 1000;

function paintBubble(ctx, car, age, size) {
  const pop = Math.min(1, age / 120);
  const fade = Math.min(1, (bubbleMs - age) / 250);
  ctx.save();
  ctx.globalAlpha = Math.max(0, fade);
  ctx.translate(car.x + 20 * size, car.y - 30 * size);
  ctx.scale(size * (.6 + .4 * pop), size * (.6 + .4 * pop));
  ctx.font = '900 15px "Malgun Gothic", sans-serif';
  const width = ctx.measureText('비켜 슈발!').width + 20;
  ctx.fillStyle = '#ffffff';
  ctx.strokeStyle = '#1f2b5c';
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  ctx.roundRect(0, -26, width, 28, 12);
  ctx.moveTo(10, 2); ctx.lineTo(-6, 14); ctx.lineTo(22, 2);
  ctx.fill(); ctx.stroke();
  // Hide the line where the tail meets the box.
  ctx.fillRect(11, -1, 10, 4);
  ctx.fillStyle = '#e8364f';
  ctx.textAlign = 'left';
  ctx.textBaseline = 'middle';
  ctx.fillText('비켜 슈발!', 10, -12);
  ctx.restore();
}

function paintCountdown(ctx, ticksToGo) {
  const lit = ticksToGo > 0 ? Math.min(3, Math.ceil(ticksToGo / tickRate)) : 0;
  const go = ticksToGo <= 0;
  ctx.fillStyle = '#1f2b5ccc';
  ctx.beginPath(); ctx.roundRect(hudW / 2 - 110, 90, 220, 76, 22); ctx.fill();
  // Red lights come on left to right as the count runs down, and all turn green at GO.
  for (let light = 0; light < 3; light++) {
    ctx.fillStyle = go ? '#3ddc84' : light < 4 - lit ? '#ff4d5e' : '#3a4060';
    ctx.beginPath(); ctx.arc(hudW / 2 - 66 + light * 66, 128, 24, 0, Math.PI * 2); ctx.fill();
  }
  hudText(ctx, go ? 'GO!' : String(lit), hudW / 2, 230, { size: 64, align: 'center', color: go ? '#3ddc84' : '#ffd84d', weight: 900 });
}

// The view follows the focused car with a little look-ahead, or shows the whole track when there is none.
function createCamera(track, canvas) {
  const camera = { x: track.xs[0], y: track.ys[0], zoom: .9, ready: false };
  return {
    follow(car) {
      camera.x = car.x;
      camera.y = car.y;
      camera.zoom = followZoom(canvas);
    },
    overview() {
      const { bounds } = scenery(track);
      camera.x = (bounds.minX + bounds.maxX) / 2;
      camera.y = (bounds.minY + bounds.maxY) / 2;
      camera.zoom = Math.min(W / (bounds.maxX - bounds.minX), H / (bounds.maxY - bounds.minY)) * 1.05;
    },
    get zoom() { return camera.zoom; },
    apply(ctx) {
      ctx.setTransform(camera.zoom, 0, 0, camera.zoom, W / 2 - camera.x * camera.zoom, H / 2 - camera.y * camera.zoom);
      const halfW = W / 2 / camera.zoom, halfH = H / 2 / camera.zoom;
      return { left: camera.x - halfW, right: camera.x + halfW, top: camera.y - halfH, bottom: camera.y + halfH };
    },
  };
}

// Held keys and touch buttons, as input bits.
function createControls(root, signal, onChange, { ignore } = {}) {
  const held = new Map();
  const bits = () => [...held.values()].reduce((sum, bit) => sum | bit, 0);
  const change = () => onChange(bits());
  window.addEventListener('keydown', event => {
    const bit = keyBits[event.code];
    if (bit === undefined || event.altKey || event.ctrlKey || event.metaKey) return;
    if (event.target.closest?.('input, textarea, select, dialog[open]') || ignore?.()) return;
    event.preventDefault();
    if (event.repeat || held.get(event.code) === bit) return;
    held.set(event.code, bit);
    change();
  }, { signal });
  window.addEventListener('keyup', event => { if (held.delete(event.code)) change(); }, { signal });
  for (const button of root.querySelectorAll('[data-mc-key]')) {
    const bit = Number(button.dataset.mcKey);
    const release = event => { if (held.delete('touch' + event.pointerId)) change(); };
    button.addEventListener('pointerdown', event => {
      event.preventDefault();
      button.setPointerCapture(event.pointerId);
      held.set('touch' + event.pointerId, bit);
      change();
    }, { signal });
    for (const name of ['pointerup', 'pointercancel', 'lostpointercapture']) button.addEventListener(name, release, { signal });
    button.addEventListener('contextmenu', event => event.preventDefault(), { signal });
  }
  return {
    bits,
    clear() {
      held.clear();
      change();
    },
  };
}

const shortName = name => name.length > 8 ? name.slice(0, 7) + '…' : name;

// The top left of the screen, with my car always in the middle: my place, lap and times, then everyone's
// place and lap as it happens, then the minimap. A minimap that would run into the speed bar goes top right.
function sidePanel(ctx, { track, lap, laps, current, best, place, field, rows = [], dots }) {
  const left = 14, width = 212;
  let top = 14;
  const own = 92;
  ctx.fillStyle = '#1f2b5c99';
  ctx.beginPath(); ctx.roundRect(left, top, width, own, 14); ctx.fill();
  if (place) hudText(ctx, `${place}위`, left + 14, top + 24, { size: 24, color: '#ffd84d', weight: 900 });
  if (place) hudText(ctx, `/ ${field}명`, left + 14 + ctx.measureText(`${place}위`).width + 6, top + 26, { size: 14, color: '#cfe6ff' });
  hudText(ctx, `LAP ${Math.min(lap, laps)}/${laps}`, place ? left + width - 14 : left + 14, top + 24,
    { size: 15, color: '#cfe6ff', align: place ? 'right' : 'left' });
  hudText(ctx, current == null ? '완주!' : formatTime(current), left + 14, top + 54, { size: 23 });
  hudText(ctx, '최고 랩 ' + formatLap(best), left + 14, top + 79, { size: 13, color: '#ffd84d' });
  top += own + 8;
  if (rows.length) {
    const rowHeight = 21;
    ctx.fillStyle = '#1f2b5c99';
    ctx.beginPath(); ctx.roundRect(left, top, width, rows.length * rowHeight + 10, 12); ctx.fill();
    rows.forEach((row, index) => {
      const y = top + 5 + index * rowHeight + rowHeight / 2;
      if (row.mine) {
        ctx.fillStyle = '#ffd84d44';
        ctx.beginPath(); ctx.roundRect(left + 4, y - rowHeight / 2 + 1, width - 8, rowHeight - 2, 7); ctx.fill();
      }
      hudText(ctx, String(index + 1), left + 18, y, { size: 13, align: 'center', color: row.mine ? '#ffd84d' : '#ffffff' });
      ctx.fillStyle = row.color;
      ctx.beginPath(); ctx.arc(left + 36, y, 5.5, 0, Math.PI * 2); ctx.fill();
      hudText(ctx, shortName(row.name), left + 48, y, { size: 12, color: row.out ? '#cfe6ff88' : '#ffffff' });
      hudText(ctx, row.finish != null ? '🏁 ' + formatTime(row.finish) : row.out ? '나감' : `${row.lap}/${laps}바퀴`,
        left + width - 10, y, { size: 11, align: 'right', color: row.finish != null ? '#ffd84d' : '#cfe6ff' });
    });
    top += rows.length * rowHeight + 18;
  }
  const map = minimapSize(track);
  if (top + map.height + 12 > hudH - 54) paintMinimap(ctx, track, dots, hudW - map.width - 26, 14);
  else paintMinimap(ctx, track, dots, left, top);
}

function speedBar(ctx, car, spec) {
  const speed = Math.sqrt(car.vx * car.vx + car.vy * car.vy);
  const share = Math.min(1, speed / spec.top);
  ctx.fillStyle = '#1f2b5c99';
  ctx.beginPath(); ctx.roundRect(14, hudH - 42, 200, 28, 10); ctx.fill();
  ctx.fillStyle = share > .92 ? '#ff9a3c' : '#4cc9f0';
  ctx.beginPath(); ctx.roundRect(20, hudH - 36, 150 * share, 16, 6); ctx.fill();
  hudText(ctx, Math.round(speed / 10) + ' km/h', 206, hudH - 28, { size: 13, align: 'right' });
}

function lapFlash(ctx, flash, now) {
  if (!flash || now - flash.at > 1800) return;
  const fade = Math.min(1, (1800 - (now - flash.at)) / 400);
  ctx.globalAlpha = fade;
  hudText(ctx, flash.text, hudW / 2, 150, { size: 34, align: 'center', color: flash.best ? '#ffd84d' : '#ffffff', weight: 900 });
  if (flash.sub) hudText(ctx, flash.sub, hudW / 2, 192, { size: 18, align: 'center', color: '#ffffff' });
  ctx.globalAlpha = 1;
}

// ---------- Time attack ----------

export function playMinicar(root, { run, map, car, save, rankings, restart, choose, userId }) {
  const canvas = root.querySelector('canvas');
  const ctx = canvas.getContext('2d');
  const cover = root.querySelector('.canvas-cover');
  const pauseButton = root.querySelector('[data-mc-pause]');
  const track = maps[mapIndex(map)];
  const spec = cars[car];
  const state = makeRace(map, car);
  const camera = createCamera(track, canvas);
  const events = [];
  const lifecycle = new AbortController();
  const signal = lifecycle.signal;
  let paused = false, stopped = false, ended = false, saving = false;
  let last = performance.now(), carry = 0, frame, flash = null;

  const controls = createControls(root, signal, bits => {
    if (paused || ended) return;
    advance(performance.now());
    if (!setInput(state, bits)) return;
    const previous = events.at(-1);
    if (previous?.[0] === state.tick) previous[1] = bits;
    else events.push([state.tick, bits]);
  });

  function advance(now) {
    if (paused || ended) return;
    carry += Math.max(0, Math.min(now - last, 250));
    last = Math.max(last, now);
    while (carry >= tickMs && !state.over) {
      stepRace(state);
      carry -= tickMs;
      if (state.lastLap) {
        const best = state.best === state.lastLap.ms && state.laps.length > 1;
        flash = { at: performance.now(), text: formatLap(state.lastLap.ms), sub: best ? '베스트 랩!' : `${state.laps.length}/${soloLaps} 바퀴`, best };
      }
    }
    if (state.over) end();
  }

  function setPaused(next) {
    if (ended || paused === next) return;
    paused = next;
    controls.clear();
    pauseButton.textContent = paused ? '계속하기' : '일시정지';
    cover.hidden = !paused;
    if (paused) {
      cover.innerHTML = '<h2>일시정지</h2><button type="button" class="button button-primary" data-resume>계속하기</button>';
      cover.querySelector('button').focus();
    }
    last = performance.now();
    carry = 0;
  }

  async function submit() {
    if (saving || stopped || !state.laps.length) return;
    saving = true;
    const status = cover.querySelector('[data-save-status]');
    const retry = cover.querySelector('[data-retry-score]');
    retry.hidden = true;
    status.textContent = '랭킹 기록 저장 중…';
    try {
      await save({ id: run.id, tick: state.tick, events: events.filter(([tick]) => tick < state.tick), car });
      if (stopped) return;
      status.textContent = '랭킹에 기록했습니다.';
      const { rows } = await rankings();
      if (stopped) return;
      const mine = rows.find(row => row.id === userId);
      cover.querySelector('[data-board]').innerHTML = (mine ? `<p>내 최고 기록 ${formatLap(mine.score)} · ${mine.rank}위</p>` : '') +
        lapTable(rows, userId, 5);
    } catch (error) {
      if (stopped) return;
      status.textContent = error.message;
      retry.hidden = false;
    } finally {
      saving = false;
    }
  }

  function end() {
    if (ended) return;
    ended = true;
    controls.clear();
    pauseButton.disabled = true;
    cover.hidden = false;
    const done = state.laps.length >= soloLaps;
    cover.innerHTML = `<h2>${done ? '타임어택 완료!' : state.laps.length ? '여기까지 기록할게요' : '바퀴를 끝내지 못했어요'}</h2>
      ${state.laps.length ? `<p class="final-score">최고 랩 ${formatLap(state.best)}</p>
      <ol class="mc-laps">${state.laps.map(ms => `<li${ms === state.best ? ' class="best"' : ''}>${formatLap(ms)}</li>`).join('')}</ol>` : ''}
      <p data-save-status role="status"></p><div class="mc-board" data-board></div>
      <div class="moves"><button type="button" class="button button-primary" data-restart>한 번 더</button>
      <button type="button" class="button button-outline" data-choose>트랙·차 바꾸기</button>
      <button type="button" class="button button-outline" data-retry-score hidden>저장 재시도</button></div>`;
    cover.querySelector('[data-restart]').focus();
    void submit();
  }

  window.addEventListener('keydown', event => {
    if ((event.code !== 'Space' && event.code !== 'Escape') || event.target.closest?.('input, textarea, dialog[open]')) return;
    if (event.code === 'Space' && event.target.closest?.('button')) return;
    event.preventDefault();
    if (!event.repeat) setPaused(!paused);
  }, { signal });
  window.addEventListener('blur', () => setPaused(true), { signal });
  document.addEventListener('visibilitychange', () => { if (document.hidden) setPaused(true); }, { signal });
  pauseButton.addEventListener('click', () => setPaused(!paused), { signal });
  root.querySelector('[data-mc-quit]').addEventListener('click', () => {
    if (ended) return;
    if (!state.laps.length) return choose();
    end();
  }, { signal });
  cover.addEventListener('click', event => {
    if (event.target.closest('[data-resume]')) setPaused(false);
    if (event.target.closest('[data-retry-score]')) void submit();
    if (event.target.closest('[data-choose]')) choose();
    const again = event.target.closest('[data-restart]');
    if (again && !again.disabled) {
      again.disabled = true;
      restart();
    }
  }, { signal });

  function paint(now) {
    advance(now);
    camera.follow(state);
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    const view = camera.apply(ctx);
    paintTrack(ctx, track, view);
    paintCar(ctx, state, car);
    startHud(ctx);
    const ticks = raceTicks(state);
    sidePanel(ctx, {
      track, lap: state.laps.length + 1, laps: soloLaps, current: Math.round((ticks - state.lapStart) * tickMs), best: state.best,
      dots: [{ x: state.x, y: state.y, color: spec.color, mine: true }],
    });
    speedBar(ctx, state, spec);
    if (state.tick < countdownTicks + tickRate * .8) paintCountdown(ctx, countdownTicks - state.tick);
    lapFlash(ctx, flash, performance.now());
    if (!stopped) frame = requestAnimationFrame(paint);
  }
  frame = requestAnimationFrame(paint);
  canvas.scrollIntoView({ block: 'center', behavior: 'smooth' });

  return {
    pause: () => setPaused(true),
    stop() {
      stopped = true;
      cancelAnimationFrame(frame);
      lifecycle.abort();
    },
  };
}

// ---------- Race with friends ----------

// Each browser drives its own car on the room's clock and shares where it is; the other cars are drawn
// from those reports, carried forward by their speed so they are not drawn where they were a moment ago.
// Alone in a room the race is a time attack: the car runs on the time attack engine and its inputs are recorded,
// so the server can replay the run and put the best lap on the track's board through `run`.
export function createRace({ userId, send, finish, run }) {
  const root = document.createElement('div');
  root.className = 'mc-stage-root';
  root.innerHTML = raceMarkup();
  const canvas = root.querySelector('canvas');
  const ctx = canvas.getContext('2d');
  const lifecycle = new AbortController();
  const controls = createControls(root, lifecycle.signal, () => {});
  const remotes = new Map();
  let room = null, track = null, camera = null, mine = null, spec = null;
  let tick = -Infinity, offset = -Infinity, frame, stopped = false, done = false, flash = null, mounted = false;
  let solo = false, events = [], soloRun = null;
  // The running order a frame ago, and when each car last said "비켜 슈발!".
  let previousOrder = [];
  const bubbles = new Map();

  const slotCar = player => makeCar(track.id, player.car ?? 0, player.slot, false);

  function reset(next) {
    track = maps[mapIndex(next.track)];
    camera = createCamera(track, canvas);
    remotes.clear();
    const me = next.players.find(player => player.id === userId && !player.vacant);
    solo = Boolean(next.solo && me);
    mine = solo ? makeRace(track.id, me.car ?? 0) : me ? slotCar(me) : null;
    spec = me ? cars[me.car ?? 0] : null;
    // The time attack engine counts its own lights, so its clock starts that much before GO.
    tick = solo ? -countdownTicks : 0;
    done = Boolean(me && me.finish !== null);
    flash = null;
    events = [];
    previousOrder = [];
    bubbles.clear();
    soloRun = solo && !done && run ? run.start().catch(() => null) : null;
  }

  async function saveRun() {
    const started = await soloRun;
    if (!started || stopped) return;
    const sub = flash?.sub;
    try {
      await run.save({ id: started.id, tick: mine.tick, events: events.filter(([at]) => at < mine.tick), car: room.players[0].car ?? 0 });
      if (flash) flash = { ...flash, at: performance.now(), sub: sub + ' · 랭킹에 기록했어요' };
    } catch (error) {
      if (flash) flash = { ...flash, at: performance.now(), sub: error.message };
    }
  }

  function remoteOf(player) {
    let remote = remotes.get(player.id);
    if (!remote) {
      const car = slotCar(player);
      remote = { ...car, sample: null, at: 0, lap: 0, cp: 0 };
      remotes.set(player.id, remote);
    }
    return remote;
  }

  function stepSolo() {
    const bits = done ? 0 : controls.bits();
    if (setInput(mine, bits) && !done) {
      const previous = events.at(-1);
      if (previous?.[0] === mine.tick) previous[1] = bits;
      else events.push([mine.tick, bits]);
    }
    stepRace(mine);
    return mine.lastLap?.ms ?? null;
  }

  function step() {
    const lap = solo ? stepSolo() : stepTogether();
    if (lap !== null && !done) {
      const best = mine.best === lap && mine.laps.length > 1;
      flash = { at: performance.now(), text: formatLap(lap), sub: best ? '베스트 랩!' : `${mine.laps.length}/${raceLaps} 바퀴`, best };
      if (mine.laps.length >= raceLaps) {
        done = true;
        const time = Math.round(mine.lapStart * tickMs);
        flash = { at: performance.now(), text: '완주! ' + formatTime(time), sub: '최고 랩 ' + formatLap(mine.best), best: true };
        finish({ time, best: mine.best });
        if (solo) void saveRun();
      }
    }
    if (!solo && tick % sendEvery === 0) {
      send(JSON.stringify({ x: mine.x, y: mine.y, h: mine.h, vx: mine.vx, vy: mine.vy, s: mine.s, k: tick, lap: mine.laps.length, cp: mine.checkpoint }));
    }
  }

  function stepTogether() {
    const others = [];
    for (const player of room.players) {
      if (player.vacant || player.id === userId) continue;
      const remote = remoteOf(player);
      others.push({ x: remote.x, y: remote.y, vx: remote.vx, vy: remote.vy, mass: cars[player.car ?? 0].mass });
    }
    drive(mine, spec, track, done ? 0 : controls.bits());
    bumpCars(mine, spec, others);
    return advanceLaps(mine, track, tick);
  }

  function moveRemotes(now) {
    for (const player of room.players) {
      if (player.vacant || player.id === userId) continue;
      const remote = remoteOf(player);
      const sample = remote.sample;
      if (!sample) continue;
      const age = Math.min(.25, (now - remote.at) / 1000);
      const tx = sample.x + sample.vx * age, ty = sample.y + sample.vy * age;
      const far = (tx - remote.x) ** 2 + (ty - remote.y) ** 2 > 150 * 150;
      remote.x = far ? tx : remote.x + (tx - remote.x) * .35;
      remote.y = far ? ty : remote.y + (ty - remote.y) * .35;
      const turn = Math.atan2(Math.sin(sample.h - remote.h), Math.cos(sample.h - remote.h));
      remote.h += far ? turn : turn * .35;
      remote.vx = sample.vx;
      remote.vy = sample.vy;
      Object.assign(remote, { s: sample.s, lap: sample.lap, cp: sample.cp });
    }
  }

  // A car has passed someone when a car that was ahead of it a frame ago is now behind it. Someone leaving
  // the race lifts the others without passing anyone, and two cars side by side swapping places say it at
  // most once every 2.5 seconds each.
  function spotOvertakes(order, now, target) {
    const ids = order.map(({ player }) => player.id);
    if (!solo && target > 0) {
      ids.forEach((id, place) => {
        const was = previousOrder.indexOf(id);
        if (was < 0 || order[place].player.finish !== null) return;
        const passed = previousOrder.slice(0, was).some(other => ids.indexOf(other) > place);
        if (passed && now - (bubbles.get(id) ?? -Infinity) > 2500) bubbles.set(id, now);
      });
    }
    previousOrder = ids;
  }

  function standings() {
    return room.players.filter(player => !player.vacant).map(player => {
      const car = player.id === userId && mine ? mine : remoteOf(player);
      const laps = player.id === userId && mine ? mine.laps.length : car.lap;
      const checkpoint = player.id === userId && mine ? mine.checkpoint : car.cp;
      return { player, car, distance: raceDistance({ laps: { length: laps }, checkpoint, s: car.s }, track) };
    }).sort((a, b) => (a.player.place ?? 99) - (b.player.place ?? 99) || b.distance - a.distance);
  }

  function paint(now) {
    if (stopped) return;
    const serverNow = Date.now() + offset;
    const target = Math.floor((serverNow - room.startAt) / tickMs);
    if (mine) {
      // A tab that was hidden catches up a few seconds at a time.
      let budget = 600;
      while (tick < target && budget-- > 0) {
        tick++;
        step();
      }
    } else tick = target;
    moveRemotes(now);
    const order = standings();
    spotOvertakes(order, now, target);
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    if (mine) camera.follow(mine);
    else camera.overview();
    const view = camera.apply(ctx);
    paintTrack(ctx, track, view);
    // Seen from far away, the cars are drawn bigger than they are so they can still be told apart.
    const size = Math.max(1, .8 / camera.zoom);
    for (const { player, car } of order.slice().reverse()) {
      if (player.id === userId) continue;
      paintCar(ctx, car, player.car ?? 0, { label: player.name, faded: player.finish !== null, size });
    }
    if (mine) paintCar(ctx, mine, room.players.find(player => player.id === userId).car ?? 0, { label: '나', mine: true });
    for (const { player, car } of order) {
      const age = now - (bubbles.get(player.id) ?? -Infinity);
      if (age < bubbleMs) paintBubble(ctx, car, age, player.id === userId ? 1 : size);
    }
    startHud(ctx);
    const field = order.length;
    const rows = solo ? [] : order.map(({ player, car }) => ({
      name: player.name, color: cars[player.car ?? 0].color, mine: player.id === userId, finish: player.finish,
      lap: Math.min(raceLaps, (player.id === userId && mine ? mine.laps.length : car.lap) + 1),
    }));
    const dots = order.map(({ player, car }, index) => ({
      x: car.x, y: car.y, color: cars[player.car ?? 0].color, mine: player.id === userId, label: solo ? '' : String(index + 1),
    }));
    if (mine) {
      const place = order.findIndex(entry => entry.player.id === userId) + 1;
      const current = done ? null : Math.max(0, Math.round((Math.max(0, tick) - mine.lapStart) * tickMs));
      sidePanel(ctx, { track, lap: mine.laps.length + 1, laps: raceLaps, current, best: mine.best, place: solo ? 0 : place, field, rows, dots });
      speedBar(ctx, mine, spec);
    } else {
      // Watching: the whole track is on screen, so only the running order and the minimap.
      sidePanel(ctx, { track, lap: Math.min(raceLaps, Math.max(0, ...rows.map(row => row.lap))), laps: raceLaps, current: Math.max(0, Math.round(target * tickMs)),
        best: null, place: 0, field, rows, dots });
    }
    // Once the winner is in, everyone sees the seconds left before the race ends.
    const winner = room.players.find(player => player.place === 1);
    if (winner && !solo && Number.isFinite(room.deadline)) {
      const left = Math.max(0, Math.ceil((room.deadline - serverNow) / 1000));
      ctx.fillStyle = '#1f2b5ccc';
      ctx.beginPath(); ctx.roundRect(hudW / 2 - 150, 14, 300, 66, 16); ctx.fill();
      hudText(ctx, `🏁 ${shortName(winner.name)} 1등 도착!`, hudW / 2, 34, { size: 15, align: 'center', color: '#ffd84d' });
      hudText(ctx, `종료까지 ${left}초`, hudW / 2, 60, { size: 22, align: 'center', color: left <= 3 ? '#ff6b7d' : '#ffffff', weight: 900 });
    }
    if (target < tickRate * .8) paintCountdown(ctx, -target);
    if (!mine && target >= 0) hudText(ctx, '관전 중', hudW / 2, hudH - 28, { size: 16, align: 'center' });
    if (solo && target < 0) hudText(ctx, '혼자 달리는 타임어택 · 가장 빠른 한 바퀴가 랭킹에 올라가요', hudW / 2, hudH * .74, { size: 16, align: 'center' });
    lapFlash(ctx, flash, performance.now());
    frame = requestAnimationFrame(paint);
  }

  return {
    get match() { return room?.match; },
    update(next) {
      // The room's clock is behind by however long the answer took, so the largest estimate is the closest.
      if (Number.isFinite(next.serverNow)) offset = Math.max(offset, next.serverNow - Date.now());
      if (!room || room.match !== next.match) reset(next);
      room = next;
      const me = next.players.find(player => player.id === userId && !player.vacant);
      if (!me && mine) mine = null;
      if (me?.finish !== null && me?.finish !== undefined) done = true;
      if (frame === undefined) frame = requestAnimationFrame(paint);
    },
    mount(host) {
      if (!host || root.parentElement === host) return;
      const first = !root.isConnected && !mounted;
      host.replaceChildren(root);
      // The race starts with the whole track view on screen.
      if (first) {
        mounted = true;
        root.scrollIntoView({ block: 'center', behavior: 'smooth' });
      }
    },
    receive(car) {
      if (!room || car.id === userId) return;
      const player = room.players.find(entry => entry.id === car.id);
      if (!player) return;
      const remote = remoteOf(player);
      if (remote.sample && car.k < remote.sample.k) return;
      remote.sample = car;
      remote.at = performance.now();
    },
    stop() {
      stopped = true;
      cancelAnimationFrame(frame);
      lifecycle.abort();
      root.remove();
    },
  };
}
