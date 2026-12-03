// splendor.js and splendor-art.js come first: views.js draws a card for its home art while this import cycle is still loading.
import {
  GOLD, cardLabel, cards, colorNames, colors, costLabel, levels, nobles, payment, reserveLimit, stuck, sum, takeProblem,
  tokenColors, tokenLimit, tokenTotal, winPoints,
} from './splendor.js';
import { cardScene, chipSvg, gemSvg, nobleSvg } from './splendor-art.js';
import { escape, rankTag } from './views.js';

const act = (label, data, classes = '', disabled = false, title = '') =>
  `<button class="app-button ${classes}" type="button" data-action="${escape(JSON.stringify(data))}" ${disabled ? 'disabled' : ''}${title ? ` title="${escape(title)}"` : ''}>${label}</button>`;

export const splendorStage = room => room.final ? '마지막 라운드' : `ROUND ${room.round}`;

// A development card: points and the bonus gem on the top band, the cost as colored coins down the left.
export function cardArt(id, classes = '') {
  const card = cards[id];
  const color = colors[card.color];
  const cost = card.cost.map((count, gem) => count ? `<i class="sp-coin c-${colors[gem]}">${count}</i>` : '').join('');
  return `<span class="sp-card c-${color} l${card.level} ${classes}" role="img" aria-label="${escape(`${cardLabel(id)} · 비용 ${costLabel(card.cost)}`)}">
    ${cardScene(card.level, color)}
    <span class="sp-band"><b class="sp-points">${card.points || ''}</b>${gemSvg(color)}</span>
    <span class="sp-cost">${cost}</span></span>`;
}

// The back of a level's deck: green, yellow and blue with one to three dots, as in the box.
export const cardBack = (level, count = null, classes = '') =>
  `<span class="sp-back l${level} ${classes}" role="img" aria-label="${level}단계 카드 더미${count == null ? '' : ` · ${count}장 남음`}">
    <span class="sp-dots">${'<i></i>'.repeat(level)}</span><span class="sp-back-seal">${gemSvg('gold')}</span><em>스플렌더</em>${count == null ? '' : `<small>${count}장</small>`}</span>`;

export function nobleArt(id, classes = '') {
  const need = nobles[id].map((count, gem) => count ? `<i class="sp-need-box c-${colors[gem]}">${count}</i>` : '').join('');
  return `<span class="sp-noble ${classes}" role="img" aria-label="귀족 3점 · ${escape(costLabel(nobles[id]))} 카드 보너스">
    ${nobleSvg(id)}<b class="sp-points">3</b><span class="sp-need">${need}</span></span>`;
}

export const chip = (color, count = null, classes = '') =>
  `<span class="sp-chip c-${tokenColors[color]} ${classes}">${chipSvg(tokenColors[color])}${count == null ? '' : `<b>${count}</b>`}</span>`;

// ui.sp holds what I picked during one turn step: gems to take, a card ('m:level:slot', 'd:level' or 'r:index') and
// tokens to give back. It counts only for the step it was picked in (app.js).
const blank = () => ({ gems: [], card: null, back: [0, 0, 0, 0, 0, 0] });
const picks = (room, ui) => ui.sp && ui.sp.turn === room.turn ? ui.sp : blank();

function pickedCard(room, me, key) {
  if (!key || !me) return null;
  const [kind, a, b] = key.split(':');
  if (kind === 'm') {
    const level = Number(a);
    const slot = Number(b);
    const id = room.market[level - 1]?.[slot];
    return id == null ? null : { id, buy: { action: 'buy', from: 'market', level, slot }, reserve: { action: 'reserve', level, slot } };
  }
  if (kind === 'd') {
    const level = Number(a);
    return room.deckCount[level - 1] ? { id: null, level, reserve: { action: 'reserve', level, slot: -1 } } : null;
  }
  const index = Number(a);
  const id = me.reserved[index]?.card;
  return id == null ? null : { id, buy: { action: 'buy', from: 'reserved', index }, reserved: true };
}

const selectable = (key, inner, chosen, label) =>
  `<button type="button" class="sp-pick${chosen ? ' picked' : ''}" data-sp-card="${key}" aria-pressed="${chosen}" aria-label="${escape(label)}">${inner}</button>`;

function tableRows(room, me, choosing, chosenKey) {
  return levels.slice().reverse().map(level => {
    const deckKey = `d:${level}`;
    const left = room.deckCount[level - 1];
    const deck = choosing && left && me.reserved.length < reserveLimit
      ? selectable(deckKey, cardBack(level, left), chosenKey === deckKey, `${level}단계 더미 맨 위 카드 (보지 않고 예약)`)
      : cardBack(level, left, left ? '' : 'empty');
    const faceUp = room.market[level - 1].map((id, slot) => {
      if (id == null) return '<span class="sp-card sp-empty" aria-label="빈 자리"></span>';
      const fresh = room.last && ['buy', 'reserve'].includes(room.last.kind) && room.last.level === level && room.last.slot === slot;
      const affordable = me && payment(me, id);
      const art = cardArt(id, `${fresh ? 'fresh' : ''}${affordable ? ' can-buy' : ''}`);
      const key = `m:${level}:${slot}`;
      return choosing ? selectable(key, art, chosenKey === key, cardLabel(id) + (affordable ? ' · 살 수 있음' : '')) : art;
    }).join('');
    return `<div class="sp-tier" aria-label="${level}단계">${deck}${faceUp}</div>`;
  }).join('');
}

function bankRow(room, choosing, sel) {
  return `<div class="sp-bank" aria-label="보석 은행">${tokenColors.map((name, color) => {
    const count = room.bank[color];
    const picked = sel.gems.filter(gem => gem === color).length;
    const art = chip(color, count, picked ? 'picked' : '') + (picked ? `<span class="sp-picked-mark">+${picked}</span>` : '');
    const label = `${colorNames[color]} ${count}개 남음`;
    return choosing && color !== GOLD
      ? `<button type="button" class="sp-bank-gem" data-sp-gem="${color}" ${count ? '' : 'disabled'} aria-pressed="${picked > 0}" aria-label="${escape(label + (picked ? ` · ${picked}개 고름` : ''))}">${art}</button>`
      : `<span class="sp-bank-gem" role="img" aria-label="${escape(label)}">${art}</span>`;
  }).join('')}</div>`;
}

const payText = pay => sum(pay) ? pay.map((count, color) => count ? `${colorNames[color]} ${count}` : '').filter(Boolean).join(' · ') : '보너스로 공짜!';

function shortText(me, id) {
  const missing = cards[id].cost.reduce((total, cost, color) => total + Math.max(0, cost - me.bonuses[color] - me.tokens[color]), 0);
  return `보석이 ${missing - me.tokens[GOLD]}개 모자라요 (황금 포함)`;
}

function cardControls(me, card) {
  const pay = card.id == null ? null : payment(me, card.id);
  const fullHand = me.reserved.length >= reserveLimit;
  const goldNote = '예약하면 황금 1개를 받아요 (남은 게 있을 때)';
  const buy = card.buy ? act(pay ? `구매하기<small>${payText(pay)}</small>` : `구매 불가<small>${shortText(me, card.id)}</small>`, card.buy, 'primary', !pay) : '';
  const reserve = card.reserve ? act(`예약하기<small>${fullHand ? `예약은 ${reserveLimit}장까지` : goldNote}</small>`, card.reserve, '', fullHand) : '';
  const shown = card.id == null ? cardBack(card.level) : cardArt(card.id);
  const what = card.id == null ? `${card.level}단계 더미 맨 위 카드 · 내용을 보지 않고 예약해요` : `${cardLabel(card.id)}${card.reserved ? ' · 내가 예약한 카드' : ''}`;
  return `<div class="sp-focus">${shown}<div><p class="app-label">${escape(what)}</p><div class="sp-focus-actions">${buy}${reserve}
    <button type="button" class="app-button small" data-sp-clear>선택 취소</button></div></div></div>`;
}

function gemControls(room, sel) {
  const problem = takeProblem(room.bank, sel.gems);
  return `<div class="sp-focus"><div class="sp-tray">${sel.gems.map(gem => chip(gem)).join('')}</div><div>
    <p class="app-label">${sel.gems.map(gem => colorNames[gem]).join(' · ')}</p>
    <div class="sp-focus-actions">${act('보석 가져오기', { action: 'take', gems: sel.gems }, 'primary', Boolean(problem), problem ?? '')}
      <button type="button" class="app-button small" data-sp-clear>선택 취소</button></div>
    ${problem ? `<p class="app-muted">${escape(problem)}</p>` : ''}</div></div>`;
}

function discardControls(me, sel) {
  const need = tokenTotal(me) - tokenLimit;
  const chosen = sum(sel.back);
  const tokens = tokenColors.map((name, color) => {
    const left = me.tokens[color] - sel.back[color];
    if (!me.tokens[color]) return '';
    return `<button type="button" class="sp-bank-gem" data-sp-back="${color}" ${left > 0 && chosen < need ? '' : 'disabled'}
      aria-label="${escape(`${colorNames[color]} 하나 돌려주기 · ${left}개 남음`)}">${chip(color, left, sel.back[color] ? 'picked' : '')}${sel.back[color] ? `<span class="sp-picked-mark">−${sel.back[color]}</span>` : ''}</button>`;
  }).join('');
  return `<p class="app-warn">토큰은 ${tokenLimit}개까지만 가질 수 있어요. 돌려줄 토큰 ${need}개를 고르세요 (${chosen}/${need})</p>
    <div class="sp-bank">${tokens}</div>
    <div class="sp-focus-actions">${act('토큰 돌려주기', { action: 'discard', gems: sel.back }, 'primary', chosen !== need)}
      <button type="button" class="app-button small" data-sp-back-reset>다시 고르기</button></div>`;
}

function controls(room, me, ui, myTurn) {
  const timer = ` · 남은 시간 <strong data-deadline="${room.deadline}"></strong>`;
  const name = escape(room.players[room.index].name);
  if (!myTurn) {
    const doing = { turn: '행동을 고르는 중', discard: '넘친 토큰을 돌려주는 중', noble: '방문할 귀족을 고르는 중' }[room.phase];
    return `<p class="app-muted">${name}님이 ${doing}${timer}</p>`;
  }
  const sel = picks(room, ui);
  if (room.phase === 'discard') return discardControls(me, sel) + `<p class="app-muted">${timer.slice(3)}</p>`;
  if (room.phase === 'noble') {
    return `<p class="app-warn">귀족 여러 명이 방문하려 해요! 한 턴에 한 명만 맞이할 수 있어요${timer}</p>
      <div class="sp-noble-choices">${room.choices.map(id => act(nobleArt(id), { action: 'noble', noble: id }, 'sp-noble-button', false, '이 귀족 맞이하기')).join('')}</div>`;
  }
  const card = pickedCard(room, me, sel.card);
  const head = `<p class="app-warn">내 차례 · 보석을 가져오거나, 카드를 사거나, 카드를 예약하세요${timer}</p>`;
  if (card) return head + cardControls(me, card);
  if (sel.gems.length) return head + gemControls(room, sel);
  const pass = stuck(room, room.deckCount, me) ? act('할 수 있는 행동이 없어요 · 차례 넘기기', { action: 'pass' }, 'wide') : '';
  return head + `<p class="app-muted">보석은 서로 다른 색 3개, 또는 4개 이상 남은 색을 두 번 눌러 2개를 가져와요. 카드를 누르면 구매·예약할 수 있어요.</p>` + pass;
}

function holdings(player) {
  return `<div class="sp-holdings">${tokenColors.map((name, color) => {
    const bonus = color === GOLD ? null : player.bonuses[color];
    const label = `${colorNames[color]}${bonus == null ? '' : ` 카드 ${bonus}장`} · 토큰 ${player.tokens[color]}개`;
    return `<span class="sp-holding${bonus || player.tokens[color] ? '' : ' none'}" role="img" aria-label="${escape(label)}">
      ${bonus == null ? '<span class="sp-bonus none"></span>' : `<span class="sp-bonus c-${name}">${gemSvg(name)}<b>${bonus}</b></span>`}
      ${chip(color, player.tokens[color])}</span>`;
  }).join('')}</div>`;
}

function reservedRow(room, player, me, choosing, chosenKey) {
  if (!player.reserved.length) return '';
  const items = player.reserved.map((entry, index) => {
    if (entry.card == null) return cardBack(entry.level, null, 'small');
    const key = `r:${index}`;
    const art = cardArt(entry.card, `small${player === me && payment(me, entry.card) ? ' can-buy' : ''}`);
    return player === me && choosing ? selectable(key, art, chosenKey === key, `예약한 ${cardLabel(entry.card)}`) : art;
  }).join('');
  return `<div class="sp-reserved"><span class="app-muted">예약 ${player.reserved.length}/${reserveLimit}</span>${items}</div>`;
}

function playerPanel(room, player, seat, me, choosing, chosenKey) {
  const playing = room.status === 'playing';
  const current = playing && seat === room.index;
  const place = room.status === 'finished' && player.place ? `<em class="sp-place${player.place === 1 ? ' gold' : ''}">${player.place}위</em>` : '';
  return `<li class="sp-player${current ? ' current' : ''}${player === me ? ' me' : ''}${room.winners.includes(player.id) ? ' won' : ''}">
    <div class="sp-player-head"><span class="player-color p${seat}"></span>
      <strong>${current ? '▶ ' : ''}${escape(player.name)}${player === me ? ' (나)' : ''}${seat === room.first ? ' <small class="sp-first">선</small>' : ''}${rankTag(room, player)}</strong>
      ${place}<span class="sp-score" aria-label="${player.points}점"><b>${player.points}</b>점</span></div>
    ${holdings(player)}
    <div class="sp-player-foot"><span class="app-muted">카드 ${player.cards.length}장 · 토큰 ${tokenTotal(player)}/${tokenLimit}</span>
      ${player.nobles.length ? `<span class="sp-mini-nobles">${player.nobles.map(id => nobleArt(id, 'small')).join('')}</span>` : ''}</div>
    ${reservedRow(room, player, me, choosing, chosenKey)}</li>`;
}

export function splendorView(room, me, ui) {
  const playing = room.status === 'playing';
  const mySeat = room.players.indexOf(me);
  const myTurn = playing && !room.paused && mySeat >= 0 && room.index === mySeat;
  const choosing = myTurn && room.phase === 'turn';
  const sel = picks(room, ui);
  const chosenKey = choosing ? sel.card : null;
  return `<div class="sp-status">
      <span>${splendorStage(room)} · 목표 <b>${winPoints}점</b>${room.final ? ' · <b class="sp-final">누군가 15점! 이번 라운드가 마지막</b>' : ''}</span>
      <span>남은 카드 ${room.deckCount.map((count, index) => `${index + 1}단계 <b>${count}</b>`).join(' · ')}</span></div>
    <div class="sp-table">
      <div class="sp-nobles" aria-label="귀족">${room.nobles.map(id => nobleArt(id)).join('') || '<p class="app-muted">남은 귀족이 없어요</p>'}</div>
      <div class="sp-market">${tableRows(room, me, choosing, chosenKey)}</div>
      ${bankRow(room, choosing, sel)}
    </div>
    ${playing && !room.paused ? `<div class="sp-controls">${controls(room, me, ui, myTurn)}</div>` : ''}
    <ul class="sp-players">${room.players.map((player, seat) => playerPanel(room, player, seat, me, choosing, chosenKey)).join('')}</ul>
    ${room.log?.length ? `<ol class="dv-log" data-log-scroll aria-label="활동 기록">${room.log.map(line => '<li>' + escape(line) + '</li>').join('')}</ol>` : ''}`;
}
