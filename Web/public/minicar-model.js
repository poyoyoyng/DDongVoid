// 미니카 레이싱: top-down mini cars on walled tracks, steered with the arrow keys. The step uses plain
// arithmetic and Math.sqrt only (no Math.sin, Math.cos or Math.atan2, whose last digits differ between
// browsers), so the server replays a time attack to exactly the lap times the player saw.
export const tickRate = 60;
const dt = 1 / tickRate;
// The lights count down 3·2·1 before the car may move; the clock of a run starts at GO.
export const countdownTicks = 3 * tickRate;
export const soloLaps = 5;
export const raceLaps = 3;
// A race: the lights take raceCountdown ms from the start to GO, so every browser has the race before it begins.
// Once someone finishes the rest have finishGrace ms, and no race runs longer than raceLimit ms after GO.
export const raceCountdown = 4500;
export const finishGrace = 10_000;
export const raceLimit = 6 * 60 * 1000;
export const maxTicks = countdownTicks + 10 * 60 * tickRate;
export const carRadius = 11;
export const carLength = 30;
export const carWidth = 16;

// Inputs are a set of bits; a run records [tick, bits] whenever they change.
export const UP = 1, DOWN = 2, LEFT = 4, RIGHT = 8;

const PI = 3.141592653589793;
const TAU = 2 * PI;
const HALF = PI / 2;

export function wrapAngle(angle) {
  return angle - TAU * Math.floor((angle + PI) / TAU);
}

// Taylor series on [−π/2, π/2]; the error is far below anything the game can show.
function sinReduced(x) {
  if (x > HALF) x = PI - x;
  else if (x < -HALF) x = -PI - x;
  const x2 = x * x;
  return x * (1 - x2 / 6 * (1 - x2 / 20 * (1 - x2 / 42 * (1 - x2 / 72 * (1 - x2 / 110 * (1 - x2 / 156 * (1 - x2 / 210)))))));
}
export const sin = angle => sinReduced(wrapAngle(angle));
export const cos = angle => sinReduced(wrapAngle(angle + HALF));

function atanSmall(z) {
  // Two half-angle steps bring |z| under 0.2, where a few series terms are enough.
  z = z / (1 + Math.sqrt(1 + z * z));
  z = z / (1 + Math.sqrt(1 + z * z));
  const z2 = z * z;
  let term = z, sum = z;
  for (let power = 3; power <= 19; power += 2) {
    term *= -z2;
    sum += term / power;
  }
  return 4 * sum;
}

export function atan2(y, x) {
  if (x === 0 && y === 0) return 0;
  if (Math.abs(x) >= Math.abs(y)) {
    const angle = atanSmall(y / x);
    return x > 0 ? angle : y >= 0 ? angle + PI : angle - PI;
  }
  const angle = atanSmall(x / y);
  return y > 0 ? HALF - angle : -HALF - angle;
}

// Stars are what the car picker shows; the numbers are what the car does.
// accel: thrust from a standstill (px/s²), fading to nothing at top speed (px/s).
// turn: steering rate (rad/s). grip: how fast sideways sliding dies out (1/s).
// mass: who pushes whom when cars touch. tough: how little speed a wall hit costs (0~1).
export const cars = [
  { id: 'toto', name: '토토', kind: '밸런스', color: '#ffcf3a', trim: '#e09a12',
    accel: 540, top: 450, turn: 2.95, grip: 8, mass: 1, tough: .35,
    stars: { accel: 3, top: 3, corner: 3, weight: 3 }, note: '모든 능력이 고른 입문용 차' },
  { id: 'bullet', name: '블릿', kind: '스피드', color: '#ff5a6e', trim: '#c22d45',
    accel: 510, top: 515, turn: 2.75, grip: 7, mass: .95, tough: .3,
    stars: { accel: 3, top: 5, corner: 2, weight: 2 }, note: '직선에서는 가장 빠르지만 코너가 어려워요' },
  { id: 'gripper', name: '그리퍼', kind: '코너링', color: '#4cc9a0', trim: '#1f8e6c',
    accel: 520, top: 420, turn: 3.4, grip: 10.5, mass: .9, tough: .3,
    stars: { accel: 3, top: 2, corner: 5, weight: 2 }, note: '코너를 속도 그대로 돌아요' },
  { id: 'dozer', name: '불도저', kind: '탱크', color: '#7b8cff', trim: '#4453c4',
    accel: 440, top: 470, turn: 2.95, grip: 9, mass: 1.6, tough: .75,
    stars: { accel: 2, top: 3, corner: 3, weight: 5 }, note: '벽에 박아도 덜 느려지고 다른 차를 밀어내요' },
  { id: 'spark', name: '스파크', kind: '로켓', color: '#ff9a3c', trim: '#d06212',
    accel: 820, top: 440, turn: 3.1, grip: 7.5, mass: .75, tough: .1,
    stars: { accel: 5, top: 2, corner: 3, weight: 1 }, note: '순식간에 최고 속도! 대신 가벼워서 잘 튕겨요' },
];

const coast = 140, brakeForce = 950, reverseAccel = 380, reverseTop = 160, bounce = .25;

// Every track is turned (by `turn` degrees clockwise) so the race sets off to the right of the screen.
// Closed centre lines through control points; the road is `half` px to each side of it, with walls at the edge.
// Obstacles are round tyre stacks on the road.
const mapList = [
  {
    id: 'monza', name: '몬차', level: '쉬움', theme: 'park', turn: 180, half: 76, ground: '#86d06f', road: '#5b6378',
    motif: '이탈리아 몬차 서킷을 따라 만든 고속 코스. 긴 직선과 넓은 커브, 부드러운 시케인 세 곳.',
    points: [[1700, 1500], [1150, 1500], [900, 1495], [740, 1445], [580, 1475], [420, 1455], [260, 1280], [230, 1000], [300, 760],
      [430, 600], [540, 540], [640, 470], [800, 380], [1000, 340], [1180, 400], [1300, 540], [1470, 715], [1640, 805], [1790, 775],
      [1960, 870], [2170, 990], [2400, 1150], [2460, 1380], [2280, 1500]],
    obstacles: [],
  },
  {
    id: 'spa', name: '스파', level: '중간', theme: 'forest', turn: 90, half: 68, ground: '#5fae5a', road: '#585e72',
    motif: '벨기에 스파 프랑코샹을 따라 만든 숲속 코스. 라 수르스 헤어핀, 오 루즈, 긴 케멜 직선, 버스 스톱 시케인.',
    points: [[300, 1060], [300, 820], [320, 620], [420, 520], [540, 560], [575, 690], [670, 850], [800, 800], [910, 690],
      [1200, 560], [1600, 440], [1900, 360], [2090, 360], [2200, 470], [2340, 480], [2450, 560], [2500, 720], [2400, 860],
      [2200, 880], [2050, 980], [2100, 1150], [2280, 1250], [2350, 1420], [2200, 1560], [1800, 1580], [1300, 1560], [900, 1490],
      [680, 1490], [520, 1420], [380, 1470], [300, 1330]],
    obstacles: [],
  },
  {
    id: 'monaco', name: '모나코', level: '어려움', theme: 'city', turn: 180, half: 58, ground: '#c9ccd4', road: '#4f5468', water: [1380, 620, 650, 500],
    motif: '모나코 시가지 서킷을 따라 만든 좁은 골목 코스. 직각 코너, 그랜드 호텔 헤어핀, 터널, 수영장 시케인.',
    points: [[1270, 1400], [900, 1400], [740, 1400], [650, 1320], [640, 900], [600, 700], [680, 560], [820, 520], [1000, 520],
      [1080, 600], [1085, 760], [1120, 850], [1230, 860], [1270, 770], [1265, 680], [1270, 560], [1360, 480], [1600, 460],
      [1900, 520], [2110, 690], [2190, 840], [2130, 960], [2200, 1090], [2140, 1190], [2000, 1215], [1880, 1240], [1780, 1300],
      [1680, 1270], [1610, 1320], [1580, 1390]],
    obstacles: [],
  },
  {
    id: 'macau', name: '마카오', level: '매우 어려움', theme: 'night', half: 50, ground: '#2f3547', road: '#5d6380',
    motif: '마카오 기아 서킷을 따라 만든 밤의 시가지 코스. 가장 좁은 도로, 리스보아 코너, 산길 S자, 멜코 헤어핀을 본뜬 지그재그 헤어핀 두 번.',
    points: [[820, 300], [1400, 300], [2000, 320], [2230, 390], [2300, 540], [2220, 660], [2300, 790], [2370, 920], [2290, 1050],
      [2140, 1080], [2000, 1010], [1860, 1070], [1760, 1190], [1600, 1210], [1450, 1150], [1300, 1190], [1150, 1200], [1000, 1200],
      [900, 1220], [880, 1300], [960, 1360], [1150, 1370], [1350, 1360], [1450, 1400], [1460, 1480], [1380, 1530], [1100, 1540],
      [800, 1530], [500, 1520], [330, 1450], [280, 1250], [330, 1050], [260, 850], [300, 600], [420, 380], [560, 310]],
    obstacles: [[1700, 305, 16], [700, 1530, 16]],
  },
];

function catmullRom(points, steps) {
  const out = [];
  const count = points.length;
  for (let index = 0; index < count; index++) {
    const [p0, p1, p2, p3] = [-1, 0, 1, 2].map(offset => points[(index + offset + count) % count]);
    for (let step = 0; step < steps; step++) {
      const t = step / steps, t2 = t * t, t3 = t2 * t;
      out.push([0, 1].map(axis => .5 * (2 * p1[axis] + (p2[axis] - p0[axis]) * t +
        (2 * p0[axis] - 5 * p1[axis] + 4 * p2[axis] - p3[axis]) * t2 + (3 * p1[axis] - p0[axis] - 3 * p2[axis] + p3[axis]) * t3)));
    }
  }
  return out;
}

// The centre line is resampled every ~10 px; the car keeps track of the piece it is on.
// Points every ~10 px along a closed line, starting at its first point.
function resample(raw) {
  const lengths = [0];
  for (let index = 1; index <= raw.length; index++) {
    const [ax, ay] = raw[index - 1], [bx, by] = raw[index % raw.length];
    lengths.push(lengths[index - 1] + Math.sqrt((bx - ax) ** 2 + (by - ay) ** 2));
  }
  const rawLength = lengths.at(-1);
  const count = Math.round(rawLength / 10);
  const xs = [], ys = [];
  let cursor = 0;
  for (let index = 0; index < count; index++) {
    const target = rawLength * index / count;
    while (lengths[cursor + 1] < target) cursor++;
    const [ax, ay] = raw[cursor], [bx, by] = raw[(cursor + 1) % raw.length];
    const t = (target - lengths[cursor]) / (lengths[cursor + 1] - lengths[cursor]);
    xs.push(ax + (bx - ax) * t);
    ys.push(ay + (by - ay) * t);
  }
  return { xs, ys };
}

// A bend tighter than the road is wide would fold the inner wall over itself, so such bends are
// eased open a little at a time until every one is at least `limit` px in radius.
function soften(xs, ys, limit) {
  const count = xs.length;
  for (let round = 0; round < 400; round++) {
    const tight = new Set();
    for (let index = 0; index < count; index++) {
      const a = (index - 3 + count) % count, b = (index + 3) % count;
      const ax = xs[index] - xs[a], ay = ys[index] - ys[a], bx = xs[b] - xs[index], by = ys[b] - ys[index];
      const turn = Math.abs(atan2(ax * by - ay * bx, ax * bx + ay * by));
      const span = (Math.sqrt(ax * ax + ay * ay) + Math.sqrt(bx * bx + by * by)) / 2;
      if (turn > 0 && span / turn < limit) for (let offset = -2; offset <= 2; offset++) tight.add((index + offset + count) % count);
    }
    if (!tight.size) return;
    const nextX = xs.slice(), nextY = ys.slice();
    for (const index of tight) {
      const before = (index - 1 + count) % count, after = (index + 1) % count;
      nextX[index] = (xs[before] + 2 * xs[index] + xs[after]) / 4;
      nextY[index] = (ys[before] + 2 * ys[index] + ys[after]) / 4;
    }
    for (let index = 0; index < count; index++) {
      xs[index] = nextX[index];
      ys[index] = nextY[index];
    }
  }
}

// Quarter turns are exact, so turning a track changes nothing about how it drives.
const turnPoint = (turn, [x, y]) => turn === 180 ? [-x, -y] : turn === 90 ? [-y, x] : [x, y];

function turned(definition) {
  const turn = definition.turn ?? 0;
  const water = definition.water && (() => {
    const [x, y, w, h] = definition.water;
    const corners = [turnPoint(turn, [x, y]), turnPoint(turn, [x + w, y + h])];
    const left = Math.min(corners[0][0], corners[1][0]), top = Math.min(corners[0][1], corners[1][1]);
    return [left, top, Math.abs(corners[1][0] - corners[0][0]), Math.abs(corners[1][1] - corners[0][1])];
  })();
  return {
    ...definition, water,
    points: definition.points.map(point => turnPoint(turn, point)),
    obstacles: definition.obstacles.map(([x, y, r]) => [...turnPoint(turn, [x, y]), r]),
  };
}

function buildTrack(original) {
  const definition = turned(original);
  const first = resample(catmullRom(definition.points, 40));
  soften(first.xs, first.ys, definition.half + 16);
  const { xs, ys } = resample(first.xs.map((x, index) => [x, first.ys[index]]));
  const count = xs.length;
  const ux = [], uy = [], segment = [], along = [0];
  for (let index = 0; index < count; index++) {
    const next = (index + 1) % count;
    const dx = xs[next] - xs[index], dy = ys[next] - ys[index];
    const length = Math.sqrt(dx * dx + dy * dy);
    segment.push(length);
    ux.push(dx / length);
    uy.push(dy / length);
    along.push(along[index] + length);
  }
  return {
    ...definition, count, xs, ys, ux, uy, segment, along, length: along[count],
    obstacles: definition.obstacles.map(([x, y, r]) => ({ x, y, r })),
  };
}

export const maps = mapList.map(buildTrack);
export const mapIndex = id => maps.findIndex(map => map.id === id);

// The nearest point of the centre line, looked for only around the piece the car was on, so a part of
// the track that passes close by is never mistaken for this one.
function locate(track, x, y, near) {
  let best = null;
  for (let offset = -8; offset <= 8; offset++) {
    const index = (near + offset + track.count) % track.count;
    const px = track.xs[index], py = track.ys[index];
    let t = (x - px) * track.ux[index] + (y - py) * track.uy[index];
    t = Math.max(0, Math.min(track.segment[index], t));
    const cx = px + track.ux[index] * t, cy = py + track.uy[index] * t;
    const distance = (x - cx) ** 2 + (y - cy) ** 2;
    if (!best || distance < best.distance) best = { index, t, cx, cy, distance };
  }
  return best;
}

// A spot `back` px behind the start line along the road and `side` px to its right.
export function gridSpot(track, back, side) {
  let target = track.length - back;
  let index = track.count - 1;
  while (index > 0 && track.along[index] > target) index--;
  const t = target - track.along[index];
  const ux = track.ux[index], uy = track.uy[index];
  return {
    x: track.xs[index] + ux * t - uy * side, y: track.ys[index] + uy * t + ux * side,
    h: atan2(uy, ux), seg: index,
  };
}

// A staggered grid like a real one: left and right in turn, each car 26 px behind the one before, the first
// just behind the line. Alone, the car starts in the middle.
export const gridSlot = (track, slot, alone = false) =>
  gridSpot(track, 34 + slot * 26, alone ? 0 : (slot % 2 ? 1 : -1) * track.half * .42);

export function makeCar(mapId, carIndex, slot = 0, alone = true) {
  const track = maps[mapIndex(mapId)];
  const spot = gridSlot(track, slot, alone);
  const car = {
    x: spot.x, y: spot.y, h: spot.h, vx: 0, vy: 0, seg: spot.seg, s: 0,
    // Checkpoints sit at each quarter of the lap and must be passed in order before the line counts.
    checkpoint: 0, laps: [], lapStart: 0, best: null, finished: null, hit: 0, impact: 0,
  };
  car.s = progressOf(track, car);
  return car;
}

function progressOf(track, car) {
  const spot = locate(track, car.x, car.y, car.seg);
  car.seg = spot.index;
  return track.along[spot.index] + spot.t;
}

// The part going into the wall bounces back weakly, and the scrape slows the rest by how hard the car hit:
// a head-on crash costs most of the speed, a graze a little, and leaning on the wall almost nothing.
function wallHit(car, spec, nx, ny) {
  const vn = car.vx * nx + car.vy * ny;
  if (vn <= 0) return;
  const tx = car.vx - vn * nx, ty = car.vy - vn * ny;
  const keep = 1 - Math.min(.45, vn / 650) * (1 - spec.tough * .6);
  car.vx = tx * keep - vn * bounce * nx;
  car.vy = ty * keep - vn * bounce * ny;
  if (vn > 60) {
    car.hit = 12;
    car.impact = Math.max(car.impact, Math.min(1, vn / 400));
  }
}

// One tick of driving: thrust or brakes along the nose, steering, grip against sliding, then walls.
export function drive(car, spec, track, input) {
  const c = cos(car.h), s = sin(car.h);
  let forward = car.vx * c + car.vy * s;
  let side = -car.vx * s + car.vy * c;
  const gas = (input & UP) !== 0, brake = (input & DOWN) !== 0;
  const steer = ((input & RIGHT) ? 1 : 0) - ((input & LEFT) ? 1 : 0);
  if (gas && !brake) {
    forward += forward < 0 ? brakeForce * dt : spec.accel * Math.max(0, 1 - forward / spec.top) * dt;
  } else if (brake && !gas) {
    if (forward > 0) forward = Math.max(0, forward - brakeForce * dt);
    else forward -= reverseAccel * Math.max(0, 1 + forward / reverseTop) * dt;
  } else {
    forward = forward > 0 ? Math.max(0, forward - coast * dt) : Math.min(0, forward + coast * dt);
  }
  // Steering works best with some speed, but a stopped car still turns a little so it can leave a wall;
  // it gets calmer near top speed.
  const pace = Math.abs(forward);
  const turn = spec.turn * Math.min(1, .3 + pace / 110) * (1 - .3 * Math.min(1, pace / spec.top));
  car.h = wrapAngle(car.h + steer * turn * (forward < 0 ? -1 : 1) * dt);
  side *= Math.max(0, 1 - spec.grip * dt);
  // Rebuilt along the old nose: the new heading drifts away from the motion until grip pulls it back.
  car.vx = forward * c - side * s;
  car.vy = forward * s + side * c;
  car.x += car.vx * dt;
  car.y += car.vy * dt;
  if (car.hit > 0) car.hit--;
  else car.impact = 0;

  const spot = locate(track, car.x, car.y, car.seg);
  car.seg = spot.index;
  const limit = track.half - carRadius;
  if (spot.distance > limit * limit) {
    const distance = Math.sqrt(spot.distance);
    const nx = (car.x - spot.cx) / distance, ny = (car.y - spot.cy) / distance;
    car.x = spot.cx + nx * limit;
    car.y = spot.cy + ny * limit;
    wallHit(car, spec, nx, ny);
  }
  for (const obstacle of track.obstacles) {
    const dx = car.x - obstacle.x, dy = car.y - obstacle.y;
    const reach = obstacle.r + carRadius;
    const distance2 = dx * dx + dy * dy;
    if (distance2 >= reach * reach) continue;
    const distance = Math.max(Math.sqrt(distance2), .001);
    const nx = dx / distance, ny = dy / distance;
    car.x = obstacle.x + nx * reach;
    car.y = obstacle.y + ny * reach;
    wallHit(car, spec, -nx, -ny);
  }
}

// Laps after `ticks` ticks since GO. A lap ends where the car crosses the start line after all three
// checkpoints, timed to the fraction of a tick by where in the tick it crossed. Returns the finished lap in ms.
export function advanceLaps(car, track, ticks) {
  const before = car.s;
  const after = progressOf(track, car);
  car.s = after;
  const quarter = track.length / 4;
  if (car.checkpoint < 3 && before < quarter * (car.checkpoint + 1) && after >= quarter * (car.checkpoint + 1) &&
      after - before < quarter) {
    car.checkpoint++;
  }
  // Crossing the line forwards: from the last part of the lap into the first.
  if (before > track.length - quarter && after < quarter) {
    if (car.checkpoint < 3) return null;
    const behind = track.length - before;
    const crossed = ticks - 1 + behind / Math.max(behind + after, 1e-9);
    const ms = Math.round((crossed - car.lapStart) * 1000 / tickRate);
    car.laps.push(ms);
    car.lapStart = crossed;
    car.checkpoint = 0;
    if (car.best === null || ms < car.best) car.best = ms;
    return ms;
  }
  // Backing over the line from the first part into the last undoes nothing; the checkpoints stay as they are.
  return null;
}

// How far round the race a car is, to put the field in order.
export const raceDistance = (car, track) => car.laps.length * track.length +
  (car.checkpoint === 0 && car.s > track.length / 2 ? car.s - track.length : car.s);

// Time attack: one car, `soloLaps` laps, and the best lap goes to the board for this map.
export function makeRace(mapId, carIndex) {
  return { map: mapId, car: carIndex, tick: 0, input: 0, over: false, lastLap: null, ...makeCar(mapId, carIndex) };
}

export const raceTicks = state => Math.max(0, state.tick - countdownTicks);

export function stepRace(state) {
  if (state.over) return;
  state.tick++;
  state.lastLap = null;
  if (state.tick > countdownTicks) {
    const track = maps[mapIndex(state.map)];
    drive(state, cars[state.car], track, state.input);
    const lap = advanceLaps(state, track, raceTicks(state));
    if (lap !== null) state.lastLap = { ms: lap, tick: state.tick };
    if (state.laps.length >= soloLaps) state.over = true;
  }
  if (state.tick >= maxTicks) state.over = true;
}

export function setInput(state, bits) {
  if (state.over || state.input === bits) return false;
  state.input = bits;
  return true;
}

// The best lap in ms of a run that may have been stopped early, or null when it cannot be replayed.
export function replayRace(mapId, endTick, events, carIndex) {
  if (mapIndex(mapId) < 0 || !Number.isInteger(carIndex) || carIndex < 0 || carIndex >= cars.length) return null;
  if (!Number.isInteger(endTick) || endTick < 1 || endTick > maxTicks || !Array.isArray(events) || events.length > 50_000) return null;
  const state = makeRace(mapId, carIndex);
  let previous = -1;
  for (const event of events) {
    if (!Array.isArray(event) || event.length !== 2) return null;
    const [tick, bits] = event;
    if (!Number.isInteger(tick) || tick <= previous || tick >= endTick || !Number.isInteger(bits) || bits < 0 || bits > 15) return null;
    while (state.tick < tick && !state.over) stepRace(state);
    if (state.over) return null;
    setInput(state, bits);
    previous = tick;
  }
  while (state.tick < endTick && !state.over) stepRace(state);
  return state.tick === endTick ? state.best : null;
}

// Multiplayer: a car only moves itself out of another one, by its share of the overlap, so each player's
// own browser settles its own car and the two halves meet.
export function bumpCars(car, spec, others) {
  for (const other of others) {
    const dx = car.x - other.x, dy = car.y - other.y;
    const reach = carRadius * 2;
    const distance2 = dx * dx + dy * dy;
    if (distance2 >= reach * reach || distance2 === 0) continue;
    const distance = Math.sqrt(distance2);
    const nx = dx / distance, ny = dy / distance;
    const share = other.mass / (spec.mass + other.mass);
    car.x += nx * (reach - distance) * share;
    car.y += ny * (reach - distance) * share;
    const closing = (car.vx - other.vx) * nx + (car.vy - other.vy) * ny;
    if (closing >= 0) continue;
    // A heavier car takes less of the knock.
    const push = -closing * 1.2 * share;
    car.vx += nx * push;
    car.vy += ny * push;
    const keep = 1 - .12 * share * Math.min(1, -closing / 300);
    car.vx *= keep;
    car.vy *= keep;
    car.hit = 12;
    car.impact = Math.max(car.impact, Math.min(1, -closing / 300));
  }
}

export const formatLap = ms => ms == null ? '-' : (ms / 1000).toFixed(3) + '초';
export function formatTime(ms) {
  if (ms == null) return '-';
  const minutes = Math.floor(ms / 60000);
  const seconds = (ms % 60000) / 1000;
  return minutes ? `${minutes}:${seconds.toFixed(3).padStart(6, '0')}` : seconds.toFixed(3) + '초';
}
