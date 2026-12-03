import { cars, formatLap, formatTime, maps, raceLaps, soloLaps } from './minicar-model.js';
import { escape, heading, rankingTabs } from './views.js';

export const statNames = [['top', '속도'], ['corner', '코너링'], ['accel', '가속'], ['weight', '무게']];

// A car from above, nose up.
export function carArt(index, size = 46) {
  const car = cars[index];
  return `<svg class="mc-car-art" viewBox="0 0 60 100" width="${size * .6}" height="${size}" aria-hidden="true">
    <ellipse cx="30" cy="54" rx="26" ry="44" fill="#1f2b5c22"/>
    ${[[6, 18], [46, 18], [6, 66], [46, 66]].map(([x, y]) => `<rect x="${x}" y="${y}" width="8" height="18" rx="3" fill="#262b3d"/>`).join('')}
    <rect x="10" y="6" width="40" height="88" rx="14" fill="${car.color}" stroke="${car.trim}" stroke-width="3"/>
    <rect x="26" y="8" width="8" height="84" fill="${car.trim}" opacity=".55"/>
    <path d="M15 34 Q30 26 45 34 L43 46 Q30 42 17 46Z" fill="#cfefff" stroke="${car.trim}" stroke-width="2"/>
    <rect x="16" y="70" width="28" height="10" rx="4" fill="#ffffff88"/>
  </svg>`;
}

// The whole track as a small picture, start line marked.
export function trackArt(map, width = 150) {
  const xs = map.xs, ys = map.ys;
  const pad = map.half + 30;
  const minX = Math.min(...xs) - pad, minY = Math.min(...ys) - pad;
  const w = Math.max(...xs) + pad - minX, h = Math.max(...ys) + pad - minY;
  const d = xs.filter((_, index) => index % 3 === 0).map((x, index) => (index ? 'L' : 'M') + Math.round(x) + ' ' + Math.round(ys[index * 3])).join('') + 'Z';
  return `<svg class="mc-track-art" viewBox="${Math.round(minX)} ${Math.round(minY)} ${Math.round(w)} ${Math.round(h)}" width="${width}" height="${Math.round(width * h / w)}" aria-hidden="true">
    <rect x="${Math.round(minX)}" y="${Math.round(minY)}" width="${Math.round(w)}" height="${Math.round(h)}" rx="60" fill="${map.ground}"/>
    <path d="${d}" fill="none" stroke="#2b3047" stroke-width="${map.half * 2 + 26}" stroke-linejoin="round"/>
    <path d="${d}" fill="none" stroke="${map.road}" stroke-width="${map.half * 2}" stroke-linejoin="round"/>
    <circle cx="${Math.round(xs[0])}" cy="${Math.round(ys[0])}" r="${map.half * .7}" fill="#fff" stroke="#22306a" stroke-width="14"/>
  </svg>`;
}

// A rating out of five as ●●●○○ with the number beside it.
export const dots = count => '●'.repeat(count) + '○'.repeat(5 - count);

// One car at a time, with < and > to look through the others; `pick` gives each car's button attributes.
export function carPicker(index, pick) {
  const car = cars[index];
  const count = cars.length;
  return `<div class="mc-picker">
    <button type="button" class="mc-arrow" ${pick((index - 1 + count) % count)} aria-label="이전 차">&lt;</button>
    <div class="mc-picker-car">
      <div class="mc-picker-art" style="--car:${car.color}">${carArt(index, 112)}</div>
      <div class="mc-picker-info">
        <p class="mc-picker-count">${index + 1} / ${count}</p>
        <h3>${car.name} <small>${car.kind}</small></h3>
        <dl class="mc-stats">${statNames.map(([key, label]) => `<dt>${label}</dt>
          <dd><span class="mc-dots" aria-hidden="true">${dots(car.stars[key])}</span> <b>${car.stars[key]}/5</b></dd>`).join('')}</dl>
        <p class="mc-note">${car.note}</p>
      </div>
    </div>
    <button type="button" class="mc-arrow" ${pick((index + 1) % count)} aria-label="다음 차">&gt;</button>
    <div class="mc-picker-list">${cars.map((entry, other) => `<button type="button" ${pick(other)} class="${other === index ? 'on' : ''}"
      aria-label="${entry.name}" aria-pressed="${other === index}"><i style="background:${entry.color}"></i></button>`).join('')}</div>
  </div>`;
}

const levelTone = { 쉬움: 'easy', 중간: 'medium', 어려움: 'hard' };

export function trackCard(map, selected, action = '', disabled = false) {
  return `<button type="button" class="mc-track${selected ? ' selected' : ''}" ${action} aria-pressed="${selected}"${disabled ? ' disabled' : ''}>
    ${trackArt(map)}<strong>${map.name} <em class="mc-level ${levelTone[map.level]}">${map.level}</em></strong>
    <span>한 바퀴 ${Math.round(map.length / 10)}m</span>
  </button>`;
}

export const controlsHelp = '↑ 가속 · ↓ 브레이크(멈추면 후진) · ← → 핸들. W A S D도 됩니다. 벽이나 다른 차에 부딪히면 느려져요.';

// The single-player page: pick a track and a car, then a time attack or a race with friends.
export function minicarHub(selection) {
  return heading('미니카 레이싱', '방향키로 미니카를 몰아 트랙별 랩타임 랭킹에 도전하세요.') + `
    <section class="panel mc-hub">
      <h2>트랙</h2>
      <div class="mc-tracks">${maps.map(map => trackCard(map, map.id === selection.map, `data-mc-map="${map.id}"`)).join('')}</div>
      <p class="mc-motif">${maps.find(map => map.id === selection.map).motif}</p>
      <h2>차</h2>
      ${carPicker(selection.car, index => `data-mc-car="${index}"`)}
      <div class="mc-start">
        <button class="button button-primary" type="button" data-start-solo>타임어택 시작 · ${soloLaps}랩</button>
        <a class="button button-outline" href="#lobby/minicar">친구와 레이스 · 방 만들기</a>
        <a class="button button-quiet" href="#rankings/minicar/${selection.map}">이 트랙 랭킹 보기</a>
      </div>
      <p class="muted">${controlsHelp} 타임어택은 ${soloLaps}바퀴 중 가장 빠른 한 바퀴가 트랙 랭킹에 올라갑니다. 중간에 그만둬도 끝낸 바퀴는 기록돼요.</p>
    </section>`;
}

export const raceMarkup = () => `<div class="mc-stage">
    <div class="canvas-wrap mc-canvas"><canvas width="960" height="600" aria-label="미니카 레이싱 화면"></canvas>
      <div class="canvas-cover" hidden></div></div>
    <div class="mc-touch" aria-label="터치 조작">
      <div class="mc-pedals"><button type="button" class="button button-primary" data-mc-key="1" aria-label="가속">▲</button>
        <button type="button" class="button button-outline" data-mc-key="2" aria-label="브레이크">▼</button></div>
      <div class="mc-wheel"><button type="button" class="button button-outline" data-mc-key="4" aria-label="왼쪽">◀</button>
        <button type="button" class="button button-outline" data-mc-key="8" aria-label="오른쪽">▶</button></div>
    </div>
  </div>`;

export const soloMarkup = (map, car) => `<section class="panel mc-solo">
    <div class="solo-hud"><div><span>${escape(maps.find(entry => entry.id === map).name)}</span> · <span>${cars[car].name}</span></div>
      <div class="mc-buttons"><button type="button" class="button button-small button-outline" data-mc-pause>일시정지</button>
      <button type="button" class="button button-small button-outline" data-mc-quit>그만하기</button></div></div>
    ${raceMarkup()}
    <p class="muted">${controlsHelp} Space·Esc로 일시정지합니다.</p>
  </section>`;

// The room before a race: the host's track, everyone's car.
function setup(room, me) {
  const picks = room.picks ?? {};
  const track = room.track ?? maps[0].id;
  const host = me && room.hostId === me.id;
  return `<div class="mc-room-setup">
    <h2>트랙 ${host ? '<small>방장이 고릅니다</small>' : `<small>방장이 고른 트랙</small>`}</h2>
    <div class="mc-tracks">${maps.map(map => trackCard(map, map.id === track,
      `data-action="${escape(JSON.stringify({ action: 'pickTrack', track: map.id }))}"`, !host)).join('')}</div>
    <p class="mc-motif">${maps.find(map => map.id === track).motif}</p>
    ${me ? `<h2>내 차</h2>${carPicker(picks[me.id] ?? 0, index => `data-action="${escape(JSON.stringify({ action: 'pickCar', car: index }))}"`)}` : ''}
    <ul class="app-seats mc-seats">${room.players.map((player, index) => `<li>${carArt(picks[player.id] ?? 0, 34)}
      <strong>P${index + 1}  ${escape(player.name)}${player.id === me?.id ? ' (나)' : ''}</strong>
      <span>${cars[picks[player.id] ?? 0].name}</span>
      <span class="${player.ready ? 'ready' : ''}">${player.ready ? '준비 완료 ✓' : '준비 대기'}</span></li>`).join('')}</ul>
    <p class="app-muted">참가자 ${room.players.length}/6 · ${raceLaps}바퀴 레이스</p>
  </div>`;
}

function results(room, me) {
  const order = [...room.players].sort((a, b) => (a.place ?? 99) - (b.place ?? 99));
  return `<table class="mc-results"><thead><tr><th scope="col">순위</th><th scope="col">닉네임</th><th scope="col">차</th>
      <th scope="col">기록</th><th scope="col">최고 랩</th></tr></thead>
    <tbody>${order.map(player => `<tr${player.id === me?.id ? ' class="mine"' : ''}>
      <td>${player.place ? player.place + '위' : '-'}</td><th scope="row">${escape(player.name)}</th>
      <td>${carArt(player.car ?? 0, 26)} ${cars[player.car ?? 0].name}</td>
      <td>${player.finish != null ? formatTime(player.finish) : '완주 못 함'}</td><td>${formatLap(player.best)}</td></tr>`).join('')}</tbody></table>`;
}

export function minicarRoom(room, me) {
  if (room.status === 'playing') return `<div class="mc-race-host" data-race-host></div>`;
  return (room.status === 'finished' && room.players.some(player => player.car !== undefined) ? results(room, me) : '') + setup(room, me);
}

export function minicarRankings(mapId, rows, userId) {
  const map = maps.find(entry => entry.id === mapId);
  return heading('랭킹', '미니카 레이싱은 트랙마다 가장 빠른 한 바퀴로 순위를 매깁니다. 같은 기록은 공동 순위예요.') + rankingTabs('minicar') + `
    <section class="panel rankings">
      <div class="tabs mc-map-tabs" aria-label="트랙">${maps.map(entry => `<a class="${entry.id === mapId ? 'selected' : ''}" href="#rankings/minicar/${entry.id}"
        ${entry.id === mapId ? 'aria-current="page"' : ''}>${entry.name}</a>`).join('')}</div>
      <h2>${map.name} <small>${map.level}</small></h2>
      ${lapTable(rows, userId)}
    </section>`;
}

export function lapTable(rows, userId, limit = Infinity) {
  const shown = rows.filter((row, index) => index < limit || row.id === userId);
  return `<table><thead><tr><th scope="col">순위</th><th scope="col">닉네임</th><th scope="col">차</th><th scope="col">최고 랩</th></tr></thead>
    <tbody>${shown.length ? shown.map(row => `<tr${row.id === userId ? ' class="reaction-mine"' : ''}>
      <td>${row.rank}위</td><th scope="row">${escape(row.name)}${row.id === userId ? ' · 나' : ''}</th>
      <td>${cars[Number(row.detail)] ? cars[Number(row.detail)].name : '-'}</td><td>${formatLap(row.score)}</td></tr>`).join('')
    : '<tr><td colspan="4" class="empty">아직 기록이 없습니다. 첫 기록에 도전하세요!</td></tr>'}</tbody></table>`;
}
