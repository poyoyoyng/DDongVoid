import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { DatabaseSync } from 'node:sqlite';
import test from 'node:test';
import {
  DOWN, LEFT, RIGHT, UP, advanceLaps, atan2, bumpCars, cars, cos, countdownTicks, drive, finishGrace, formatLap, formatTime,
  makeCar, makeRace, mapIndex, maps, raceCountdown, raceLaps, replayRace, setInput, sin, soloLaps, stepRace, tickRate,
} from '../public/minicar-model.js';
import { applyAction, createRoom, expireRoom, roomView } from '../src/games.js';
import { carPacket } from '../src/minicar.js';
import { fastestFirst, saveBest } from '../src/solo-bests.js';
import { canTakeSeat, playPath } from '../public/rules.js';
import { home, roomPage } from '../public/views.js';
import { minicarHub, minicarRankings } from '../public/minicar-view.js';

const players = ['민트', '고양이', '보라'].map((name, index) => ({ id: String(index), name }));
const now = 1_000_000;

// Drives round the centre line: steers at a point ahead and brakes for the bends it can see coming.
function bot(state, track, spec) {
  const speed = Math.hypot(state.vx, state.vy);
  const ahead = (state.seg + 5 + Math.floor(speed / 45)) % track.count;
  // Passes a tyre stack near the point it is heading for on the side it is already on.
  let tx = track.xs[ahead], ty = track.ys[ahead];
  for (const obstacle of track.obstacles) {
    if (Math.hypot(obstacle.x - tx, obstacle.y - ty) > 160) continue;
    const side = (state.y - obstacle.y) * track.ux[ahead] - (state.x - obstacle.x) * track.uy[ahead] < 0 ? -1 : 1;
    tx -= track.uy[ahead] * (obstacle.r + 30) * side;
    ty += track.ux[ahead] * (obstacle.r + 30) * side;
  }
  let diff = Math.atan2(ty - state.y, tx - state.x) - state.h;
  diff = Math.atan2(Math.sin(diff), Math.cos(diff));
  let bits = diff > .05 ? RIGHT : diff < -.05 ? LEFT : 0;
  let limit = Infinity;
  for (let distance = 0; distance < speed * speed / 1900 + 160; distance += 10) {
    const a = (state.seg + distance / 10) % track.count, b = (a + 12) % track.count;
    const bend = Math.abs(Math.atan2(Math.sin(Math.atan2(track.uy[b], track.ux[b]) - Math.atan2(track.uy[a], track.ux[a])),
      Math.cos(Math.atan2(track.uy[b], track.ux[b]) - Math.atan2(track.uy[a], track.ux[a])))) / 120 + 1e-6;
    const corner = (spec.turn / bend) / (1 + .3 * spec.turn / (bend * spec.top)) * .9;
    limit = Math.min(limit, Math.sqrt(corner * corner + 1900 * Math.max(0, distance - 20)));
  }
  if (speed > limit + 8) bits |= DOWN;
  else if (speed < limit) bits |= UP;
  return bits;
}

function botRun(mapId, carIndex, stopAfter = soloLaps) {
  const state = makeRace(mapId, carIndex);
  const track = maps[mapIndex(mapId)];
  const events = [];
  while (!state.over && state.laps.length < stopAfter) {
    if (setInput(state, state.tick >= countdownTicks ? bot(state, track, cars[carIndex]) : 0)) events.push([state.tick, state.input]);
    stepRace(state);
  }
  return { state, events };
}

test('삼각함수는 Math의 값과 같고 브라우저마다 다를 수 있는 Math 함수 없이 계산한다', () => {
  for (let angle = -20; angle <= 20; angle += .137) {
    assert.ok(Math.abs(sin(angle) - Math.sin(angle)) < 1e-9);
    assert.ok(Math.abs(cos(angle) - Math.cos(angle)) < 1e-9);
  }
  for (const [y, x] of [[1, 2], [-3, 1], [2, -5], [-1, -1], [0, -1], [5, 0], [-5, 0], [.001, 1000]]) {
    assert.ok(Math.abs(atan2(y, x) - Math.atan2(y, x)) < 1e-9, `${y}, ${x}`);
  }
  const source = readFileSync(new URL('../public/minicar-model.js', import.meta.url), 'utf8');
  assert.doesNotMatch(source, /Math\.(sin|cos|tan|atan|atan2|exp|log|pow|hypot)\(/);
});

test('트랙 3개는 서로 겹치지 않고 가장 급한 커브도 도로 폭보다 넓게 돈다', () => {
  assert.equal(maps.length, 3);
  for (const track of maps) {
    for (let i = 0; i < track.count; i += 2) {
      for (let j = 0; j < track.count; j += 2) {
        const apart = Math.min(Math.abs(i - j), track.count - Math.abs(i - j)) * 10;
        if (apart < 400) continue;
        assert.ok(Math.hypot(track.xs[i] - track.xs[j], track.ys[i] - track.ys[j]) > track.half * 2 + 40, track.id);
      }
    }
    for (let index = 0; index < track.count; index++) {
      const a = (index - 3 + track.count) % track.count, b = (index + 3) % track.count;
      const turn = Math.abs(Math.atan2(track.ux[a] * track.uy[b] - track.uy[a] * track.ux[b], track.ux[a] * track.ux[b] + track.uy[a] * track.uy[b]));
      assert.ok(60 / turn > track.half + 10, `${track.id} ${index}`);
    }
  }
});

test('차 5종은 가속·최고속도·코너링·무게가 서로 다르다', () => {
  assert.equal(cars.length, 5);
  // A straight road far longer than any car can drive in ten seconds.
  const count = 1000;
  const straight = {
    count, half: 500, obstacles: [], xs: Array.from({ length: count }, (_, index) => index * 10), ys: Array(count).fill(0),
    ux: Array(count).fill(1), uy: Array(count).fill(0), segment: Array(count).fill(10),
  };
  const speedAfter = (index, ticks) => {
    const car = { x: 20, y: 0, h: 0, vx: 0, vy: 0, seg: 2, hit: 0, impact: 0 };
    for (let tick = 0; tick < ticks; tick++) drive(car, cars[index], straight, UP);
    return Math.hypot(car.vx, car.vy);
  };
  const quick = cars.map((_, index) => speedAfter(index, 30));
  const flat = cars.map((_, index) => speedAfter(index, 600));
  const top = Math.max(...flat);
  assert.equal(quick.indexOf(Math.max(...quick)), cars.findIndex(car => car.id === 'spark'));
  assert.equal(flat.indexOf(top), cars.findIndex(car => car.id === 'bullet'));
  cars.forEach((car, index) => assert.ok(flat[index] > car.top * .95 && flat[index] <= car.top + 1e-6, car.name));
  assert.equal(Math.max(...cars.map(car => car.turn)), cars.find(car => car.id === 'gripper').turn);
  assert.equal(Math.max(...cars.map(car => car.mass)), cars.find(car => car.id === 'dozer').mass);
});

test('벽에 정면으로 박으면 크게, 스치면 조금 느려지고 튼튼한 차는 덜 느려진다', () => {
  // A straight road along y = 0 with its walls 70 px to each side.
  const count = 1000;
  const track = {
    count, half: 70, obstacles: [], xs: Array.from({ length: count }, (_, index) => index * 10), ys: Array(count).fill(0),
    ux: Array(count).fill(1), uy: Array(count).fill(0), segment: Array(count).fill(10),
  };
  const crash = (index, angle) => {
    const car = { x: 2000, y: -track.half + 20, h: -angle, vx: 400 * Math.cos(-angle), vy: 400 * Math.sin(-angle), seg: 200, hit: 0, impact: 0 };
    for (let tick = 0; tick < 6; tick++) drive(car, cars[index], track, 0);
    return Math.hypot(car.vx, car.vy) / 400;
  };
  const toto = cars.findIndex(car => car.id === 'toto');
  const headOn = crash(toto, Math.PI / 2), glancing = crash(toto, .25);
  assert.ok(headOn < .4, 'head-on ' + headOn);
  assert.ok(glancing > .75 && glancing < .97, 'glancing ' + glancing);
  assert.ok(crash(cars.findIndex(car => car.id === 'dozer'), .5) > crash(cars.findIndex(car => car.id === 'spark'), .5));
});

test('출발선 뒤에서 처음 넘는 것은 바퀴로 치지 않고, 체크포인트를 모두 지나야 한 바퀴가 된다', () => {
  const track = maps[0];
  const car = makeCar(track.id, 0);
  assert.ok(car.s > track.length * .9);
  const at = s => {
    let index = 0;
    while (track.along[index + 1] < s) index++;
    Object.assign(car, { x: track.xs[index], y: track.ys[index], seg: index });
  };
  let tick = 0;
  // Over the line from the grid: no lap.
  for (const s of [track.length - 5, 15]) { at(s); assert.equal(advanceLaps(car, track, ++tick), null); }
  // Back over the line and forwards again without going round: still no lap.
  for (const s of [track.length - 15, 15]) { at(s); assert.equal(advanceLaps(car, track, ++tick), null); }
  // Round the track in small steps: one lap at the line.
  let laps = [];
  for (let s = 30; s < track.length * 2 + 60; s += 40) {
    at(s % track.length);
    const lap = advanceLaps(car, track, ++tick);
    if (lap !== null) laps.push(lap);
  }
  assert.equal(laps.length, 2);
  assert.equal(car.laps.length, 2);
  assert.equal(car.best, Math.min(...laps));
});

test('봇이 모든 트랙을 모든 차로 5바퀴 돌고, 서버 재생은 같은 최고 랩을 낸다', () => {
  for (const track of maps) {
    const bests = cars.map((_, index) => {
      const { state, events } = botRun(track.id, index);
      assert.equal(state.laps.length, soloLaps, `${track.id} ${index}`);
      assert.ok(state.over);
      assert.equal(replayRace(track.id, state.tick, events, index), state.best);
      return state.best;
    });
    // Each track suits another kind of car, but none is more than about 8% off the fastest.
    assert.ok(Math.max(...bests) / Math.min(...bests) < 1.08, track.id + ' ' + bests.map(formatLap).join(' '));
  }
});

test('중간에 그만둔 기록도 재생하고, 다른 차나 조작으로는 같은 기록이 나오지 않는다', () => {
  const { state, events } = botRun('spa', 2, 2);
  assert.equal(state.laps.length, 2);
  assert.equal(replayRace('spa', state.tick, events, 2), state.best);
  assert.notEqual(replayRace('spa', state.tick, events, 1), state.best);
  assert.equal(replayRace('spa', countdownTicks + 30, [], 0), null);
  assert.equal(replayRace('nowhere', state.tick, events, 2), null);
  assert.equal(replayRace('spa', state.tick, events, 9), null);
  assert.equal(replayRace('spa', state.tick, [[10, 1], [10, 0]], 2), null);
  assert.equal(replayRace('spa', state.tick, [[10, 16]], 2), null);
  assert.equal(replayRace('spa', state.tick, [[state.tick, 1]], 2), null);
});

test('차끼리 부딪히면 겹친 만큼 무게 비율로 밀려나고 무거운 차가 덜 밀린다', () => {
  const spark = cars.find(car => car.id === 'spark'), dozer = cars.find(car => car.id === 'dozer');
  const hit = (spec, other) => {
    const car = { x: 0, y: 0, vx: 200, vy: 0, hit: 0, impact: 0 };
    bumpCars(car, spec, [{ x: 15, y: 0, vx: -100, vy: 0, mass: other.mass }]);
    return car;
  };
  const light = hit(spark, dozer), heavy = hit(dozer, spark);
  assert.ok(light.x < heavy.x);
  assert.ok(light.vx < heavy.vx);
  assert.ok(light.hit > 0);
});

test('랩 시간과 기록을 읽기 쉽게 보여 준다', () => {
  assert.equal(formatLap(12345), '12.345초');
  assert.equal(formatLap(null), '-');
  assert.equal(formatTime(65_432), '1:05.432');
  assert.equal(formatTime(9_500), '9.500초');
});

function race(count = 2) {
  const room = createRoom('room', 'minicar', '레이스', players[0], now);
  const play = (index, input, at = now) => applyAction(room, players[index],
    { revision: room.revision, match: room.match, seatEpoch: room.seatEpoch, ...input }, at, () => 0);
  for (let index = 1; index < count; index++) play(index, { action: 'join' });
  return { room, play };
}

test('방장은 트랙을, 각자는 차를 고르고 모두 준비하면 신호등 뒤에 출발한다', () => {
  const { room, play } = race(3);
  assert.throws(() => play(1, { action: 'pickTrack', track: 'spa' }), /방장만/);
  play(1, { action: 'pickCar', car: 3 });
  play(2, { action: 'ready', ready: true });
  play(0, { action: 'pickTrack', track: 'spa' });
  assert.equal(room.players[2].ready, false, '트랙을 바꾸면 다시 준비한다');
  assert.equal(play(0, { action: 'pickTrack', track: 'spa' }), false);
  assert.throws(() => play(0, { action: 'pickCar', car: 7 }), /차를/);
  assert.throws(() => play(0, { action: 'pickTrack', track: 'moon' }), /트랙을/);
  for (const index of [0, 1, 2]) play(index, { action: 'ready', ready: true });
  assert.equal(room.status, 'playing');
  assert.equal(room.track, 'spa');
  assert.equal(room.startAt, now + raceCountdown);
  assert.deepEqual(room.players.map(player => [player.car, player.slot]), [[0, 0], [3, 1], [0, 2]]);
  assert.throws(() => play(0, { action: 'pickCar', car: 1 }), /경기 중/);
  assert.equal(canTakeSeat(room), false);
  const view = roomView(room, '0');
  assert.ok(Number.isFinite(view.serverNow));
  assert.match(roomPage(view, '0', { connected: true, held: [] }), /data-race-host/);
});

test('완주 기록은 방의 시계와 맞아야 하고, 1등이 들어오면 나머지는 30초 안에 들어와야 한다', () => {
  const { room, play } = race(3);
  for (const index of [0, 1, 2]) play(index, { action: 'ready', ready: true });
  const go = room.startAt;
  assert.throws(() => play(0, { action: 'finish', time: 40_000, best: 12_000 }, go + 20_000), /완주 기록/);
  assert.throws(() => play(0, { action: 'finish', time: 2000, best: 600 }, go + 2000), /완주 기록/);
  assert.throws(() => play(0, { action: 'finish', time: 40_000, best: 41_000 }, go + 40_000), /랩 기록/);
  play(1, { action: 'finish', time: 40_000, best: 12_500 }, go + 40_300);
  assert.equal(room.players[1].place, 1);
  assert.equal(room.deadline, go + 40_300 + finishGrace);
  assert.throws(() => play(1, { action: 'finish', time: 41_000, best: 12_500 }, go + 41_300), /이미/);
  play(0, { action: 'finish', time: 45_000, best: 13_000 }, go + 45_200);
  assert.equal(room.status, 'playing');
  // The third car never makes it: the race ends when the grace runs out.
  assert.equal(expireRoom(room, go + 40_300 + finishGrace - 1), false);
  assert.equal(expireRoom(room, go + 40_300 + finishGrace), true);
  assert.equal(room.status, 'finished');
  assert.deepEqual(room.winners, ['1']);
  assert.match(room.endReason, /고양이 1등 · 40\.000초/);
  const page = roomPage(roomView(room, '0'), '0', { connected: true, held: [] });
  assert.match(page, /완주 못 함/);
  assert.match(page, /2위로 완주!/);
});

test('레이스 중 나간 자리는 기다리지 않고, 남은 사람이 모두 들어오면 끝난다', () => {
  const { room, play } = race(2);
  play(0, { action: 'ready', ready: true });
  play(1, { action: 'ready', ready: true });
  const deadline = room.deadline;
  play(1, { action: 'spectate' }, now + 10_000);
  assert.equal(room.deadline, deadline);
  assert.equal(roomView(room, '0').paused, false);
  assert.equal(canTakeSeat(room), false);
  play(0, { action: 'finish', time: 40_000, best: 12_000 }, room.startAt + 40_100);
  assert.equal(room.status, 'finished');
  assert.deepEqual(room.winners, ['0']);
});

test('실시간 위치는 숫자만 골라 다시 보내고 이상한 값은 버린다', () => {
  const packet = carPacket('7', { x: 1.234, y: 2, h: .5, vx: 3, vy: 4, s: 100, k: 30, lap: 1, cp: 2, extra: 'no' });
  assert.deepEqual(packet, { id: '7', x: 1.23, y: 2, h: .5, vx: 3, vy: 4, s: 100, k: 30, lap: 1, cp: 2 });
  assert.equal(carPacket('7', { ...packet, x: 'a' }), null);
  assert.equal(carPacket('7', { ...packet, y: Infinity }), null);
  assert.equal(carPacket('7', { ...packet, k: 1.5 }), null);
  assert.equal(carPacket('7', null), null);
});

test('트랙별 최고 랩은 짧을수록 좋고, 더 빠를 때만 기록과 차를 바꾼다', context => {
  const sqlite = new DatabaseSync(':memory:');
  context.after(() => sqlite.close());
  for (const file of ['0001_initial.sql', '0009_solo_detail.sql']) sqlite.exec(readFileSync(new URL('../migrations/' + file, import.meta.url), 'utf8'));
  sqlite.prepare('INSERT INTO accounts VALUES (?, ?, ?, ?, ?)').run('me', 'me', 'me', '', 0);
  const db = { prepare: sql => ({ bind: (...values) => () => sqlite.prepare(sql).run(...values) }) };
  const finish = (id, game, score, detail) => {
    sqlite.prepare('INSERT INTO solo_runs VALUES (?, ?, ?, ?, ?, ?, ?)').run(id, 'me', game, 0, 0, score, detail);
    saveBest(db, id, game)();
    return { ...sqlite.prepare('SELECT score, detail FROM solo_bests WHERE game = ?').get(game) };
  };
  assert.deepEqual(finish('a', 'minicar-monza', 12_000, '1'), { score: 12_000, detail: '1' });
  assert.deepEqual(finish('b', 'minicar-monza', 12_500, '3'), { score: 12_000, detail: '1' });
  assert.deepEqual(finish('c', 'minicar-monza', 11_800, '2'), { score: 11_800, detail: '2' });
  assert.deepEqual(finish('d', 'dodge', 300, null), { score: 300, detail: null });
  assert.deepEqual(finish('e', 'dodge', 500, null), { score: 500, detail: null });
  assert.ok(fastestFirst('minicar-spa') && fastestFirst('reaction') && !fastestFirst('dodge'));
});

test('홈은 트랙·차 고르기 화면으로, 랭킹은 트랙별 랩타임 표로 이어진다', () => {
  assert.equal(playPath('minicar'), 'play');
  assert.equal(playPath('omok'), 'lobby');
  assert.match(home(), /href="#play\/minicar"/);
  const hub = minicarHub({ map: 'spa', car: 2 });
  assert.equal(hub.match(/data-mc-map/g).length, 3);
  assert.match(hub, /data-mc-map="spa" aria-pressed="true"/);
  assert.match(hub, /href="#rankings\/minicar\/spa"/);
  assert.match(hub, /스파 프랑코샹/);
  // One car at a time: < goes to the one before, > to the one after, and each stat reads ●●●○○ 3/5.
  assert.match(hub, /data-mc-car="1" aria-label="이전 차">&lt;/);
  assert.match(hub, /data-mc-car="3" aria-label="다음 차">&gt;/);
  assert.match(hub, /3 \/ 5/);
  assert.match(hub, /<h3>그리퍼 <small>코너링<\/small><\/h3>/);
  assert.match(hub, /<dt>코너링<\/dt>\s*<dd><span class="mc-dots" aria-hidden="true">●●●●●<\/span> <b>5\/5<\/b>/);
  assert.match(hub, /<dt>속도<\/dt>\s*<dd><span class="mc-dots" aria-hidden="true">●●○○○<\/span> <b>2\/5<\/b>/);
  const last = minicarHub({ map: 'spa', car: 4 });
  assert.match(last, /data-mc-car="0" aria-label="다음 차"/);
  const board = minicarRankings('spa', [{ id: 'me', name: '<나>', score: 19_204, detail: '2', rank: 1 }], 'me');
  assert.match(board, /19\.204초/);
  assert.match(board, /그리퍼/);
  assert.match(board, /&lt;나&gt;/);
  assert.match(board, /class="selected" href="#rankings\/minicar\/spa"/);
});

test('레이스 결과는 승패 랭킹에 넣지 않는다', () => {
  const source = readFileSync(new URL('../src/room.js', import.meta.url), 'utf8');
  assert.match(source, /unratedGames = new Set\(\['seotda', 'minicar'\]\)/);
  assert.equal(raceLaps, 3);
  assert.equal(tickRate, 60);
});

test('차마다 특징에 맞는 다른 그림이 있다', async () => {
  const { carArt, carShapes } = await import('../public/minicar-art.js');
  const pictures = cars.map((_, index) => carArt(index));
  assert.deepEqual(Object.keys(carShapes).sort(), cars.map(car => car.id).sort());
  assert.equal(new Set(pictures.map(picture => picture.replace(/#[0-9a-f]{6}/gi, ''))).size, cars.length, '색만 다른 그림이 없다');
  assert.ok(carShapes.spark.parts.some(([kind]) => kind === 'flame'), '로켓은 부스터 불꽃');
  assert.ok(carShapes.dozer.parts.some(([kind, points]) => kind === 'poly' && points.some(([x]) => x >= 19)), '불도저는 앞쪽 날');
});

test('방은 1~8명이고, 혼자 준비하면 바로 타임어택이 시작된다', () => {
  const { room, play } = race(1);
  play(0, { action: 'pickTrack', track: 'monaco' });
  play(0, { action: 'ready', ready: true });
  assert.equal(room.status, 'playing');
  assert.equal(room.solo, true);
  assert.match(roomPage(roomView(room, '0'), '0', { connected: true, held: [] }), /타임어택 중!/);
  play(0, { action: 'finish', time: 50_000, best: 16_000 }, room.startAt + 50_200);
  assert.equal(room.status, 'finished');
  assert.match(room.endReason, /타임어택 완주 · 50\.000초 · 최고 랩 16\.000초/);
  const crowd = createRoom('big', 'minicar', '꽉 찬 방', players[0], now);
  for (let index = 1; index < 8; index++) applyAction(crowd, { id: 'p' + index, name: '선수' + index }, { action: 'join' }, now);
  assert.equal(crowd.players.length, 8);
  assert.throws(() => applyAction(crowd, { id: 'p9', name: '아홉째' }, { action: 'join' }, now), /빈 참가 자리/);
  const { room: pair, play: pairPlay } = race(2);
  pairPlay(0, { action: 'ready', ready: true });
  pairPlay(1, { action: 'ready', ready: true });
  assert.equal(pair.solo, false);
});

test('8명은 실제 그리드처럼 좌우로 엇갈려 한 대씩 뒤에 서고, 모두 출발선 뒤 직선 위에 있다', async () => {
  const { gridSlot } = await import('../public/minicar-model.js');
  for (const track of maps) {
    const spots = Array.from({ length: 8 }, (_, slot) => gridSlot(track, slot));
    for (let slot = 0; slot < 8; slot++) {
      const spot = spots[slot];
      for (const other of spots.slice(slot + 1)) assert.ok(Math.hypot(spot.x - other.x, spot.y - other.y) > 44, track.id);
      // Along the straight the line starts: every car faces the same way.
      assert.ok(Math.abs(Math.atan2(Math.sin(spot.h - spots[0].h), Math.cos(spot.h - spots[0].h))) < .12, track.id + ' ' + slot);
      if (slot) {
        const side = (spot.x - track.xs[0]) * -track.uy[0] + (spot.y - track.ys[0]) * track.ux[0];
        const before = (spots[slot - 1].x - track.xs[0]) * -track.uy[0] + (spots[slot - 1].y - track.ys[0]) * track.ux[0];
        assert.ok(Math.sign(side) !== Math.sign(before), '좌우로 엇갈린다');
      }
    }
  }
});
