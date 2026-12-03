import { cars, finishGrace, formatLap, formatTime, maps, raceCountdown, raceLaps, raceLimit } from '../public/minicar-model.js';
import { requireThat } from './http.js';
// Faster than this per lap is not a real lap on any track.
const minLap = 4000;

const setupActions = new Set(['pickCar', 'pickTrack']);
export const isMinicarSetup = action => setupActions.has(action);

// Before a race: the host picks the track for everyone and each player picks a car. Picks stay for the next race.
export function minicarSetup(room, player, input) {
  requireThat(room.status !== 'playing', '경기 중에는 바꿀 수 없습니다.');
  room.picks ??= {};
  if (input.action === 'pickCar') {
    requireThat(Number.isInteger(input.car) && input.car >= 0 && input.car < cars.length, '차를 골라 주세요.');
    if (room.picks[player.id] === input.car) return false;
    room.picks[player.id] = input.car;
    return true;
  }
  requireThat(room.hostId === player.id, '방장만 트랙을 고를 수 있습니다.', 403);
  requireThat(maps.some(map => map.id === input.track), '트랙을 골라 주세요.');
  if ((room.track ?? maps[0].id) === input.track) return false;
  room.track = input.track;
  // Everyone agreed to the old track, so they get ready again for the new one.
  for (const candidate of room.players) candidate.ready = false;
  return true;
}

export function startMinicar(room, now) {
  room.track ??= maps[0].id;
  room.picks ??= {};
  room.startAt = now + raceCountdown;
  room.deadline = room.startAt + raceLimit;
  room.finishers = 0;
  // Alone, the race is a time attack with nobody else on the track.
  room.solo = room.players.length === 1;
  room.players.forEach((player, slot) => Object.assign(player, {
    car: room.picks[player.id] ?? 0, slot, finish: null, best: null, place: null,
  }));
}

// A player's browser reports the race time from GO and the best lap when its car crosses the line for the last time.
// The time must agree with the room's own clock, so nobody finishes before the race could have been driven.
export function minicarAction(room, player, input, now) {
  requireThat(input.action === 'finish', '알 수 없는 행동입니다.');
  requireThat(player.finish === null, '이미 완주했습니다.');
  const { time, best } = input;
  const elapsed = now - room.startAt;
  requireThat(Number.isInteger(time) && time >= raceLaps * minLap && time <= elapsed + 2000 && time >= elapsed - 5000,
    '완주 기록을 확인할 수 없습니다.');
  requireThat(Number.isInteger(best) && best >= minLap && best <= time, '랩 기록을 확인할 수 없습니다.');
  player.finish = time;
  player.best = best;
  player.place = ++room.finishers;
  if (player.place === 1) room.deadline = Math.min(room.deadline, now + finishGrace);
  settleMinicar(room);
}

// Ends the race once every car still in it has finished; a seat left empty counts as out of the race.
export function settleMinicar(room) {
  if (room.status !== 'playing') return;
  if (room.players.some(player => !player.vacant && player.finish === null)) return;
  endRace(room);
}

function endRace(room) {
  const winner = room.players.find(player => player.place === 1);
  room.status = 'finished';
  room.winners = winner && !winner.vacant ? [winner.id] : [];
  room.endReason = room.solo
    ? (winner ? `타임어택 완주 · ${formatTime(winner.finish)} · 최고 랩 ${formatLap(winner.best)}` : '타임어택을 끝내지 못했습니다.')
    : winner ? `${winner.name} 1등 · ${formatTime(winner.finish)}` : '완주한 사람이 없습니다.';
  room.deadline = null;
}

export function expireMinicar(room) {
  endRace(room);
}

// Browsers set their race clock from the room's.
export function minicarView(view) {
  view.serverNow = Date.now();
}

// A live position from a player's car, trimmed to plain numbers before it goes to everyone else in the room.
export function carPacket(id, data) {
  if (!data || typeof data !== 'object') return null;
  const fields = ['x', 'y', 'h', 'vx', 'vy', 's'];
  const car = { id };
  for (const field of fields) {
    const value = data[field];
    if (typeof value !== 'number' || !Number.isFinite(value) || Math.abs(value) > 100_000) return null;
    car[field] = Math.round(value * 100) / 100;
  }
  for (const field of ['k', 'lap', 'cp']) {
    if (!Number.isInteger(data[field]) || data[field] < 0 || data[field] > 1_000_000) return null;
    car[field] = data[field];
  }
  return car;
}
