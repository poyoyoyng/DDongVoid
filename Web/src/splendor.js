import {
  GOLD, bonuses, cardLabel, cards, colorNames, gemCount, goldCount, levels, nobleCount, nobleReady, payment, points,
  reserveLimit, stepTime, stuck, sum, takeProblem, tokenLimit, tokenTotal, winPoints,
} from '../public/splendor.js';
import { requireThat } from './http.js';

const integerIn = (value, first, last) => Number.isInteger(value) && value >= first && value <= last;
const gemList = gems => gems.map(color => colorNames[color]).join(' · ');
const countList = counts => counts.map((count, color) => count ? `${colorNames[color]} ${count}` : '').filter(Boolean).join(' · ');

// The room keeps a long history; the log box shows five lines and scrolls for the rest.
function note(room, text) {
  room.log = [...(room.log ?? []), text].slice(-50);
}

function shuffle(items, random) {
  for (let index = items.length - 1; index > 0; index--) {
    const other = random(index + 1);
    [items[index], items[other]] = [items[other], items[index]];
  }
  return items;
}

// decks and market are indexed by level − 1; an empty market slot is null once its deck runs out.
export function startSplendor(room, random, now) {
  const count = room.players.length;
  const decks = levels.map(level => shuffle(cards.filter(card => card.level === level).map(card => card.id), random));
  const first = random(count);
  Object.assign(room, {
    bank: [...Array(5).fill(gemCount(count)), goldCount],
    decks,
    market: decks.map(deck => deck.splice(0, 4)),
    nobles: shuffle(Array.from({ length: 10 }, (_, id) => id), random).slice(0, nobleCount(count)),
    first, index: first, round: 1, final: false, phase: 'turn', choices: null, last: null, log: [], visits: 0,
    deadline: now + stepTime,
  });
  room.players.forEach(player => Object.assign(player, { tokens: [0, 0, 0, 0, 0, 0], cards: [], reserved: [], nobles: [], place: null }));
  note(room, `게임 시작 · ${room.players[first].name}님부터 · ${winPoints}점을 먼저 넘기면 그 라운드까지 하고 끝나요`);
}

function refill(room, level, slot) {
  room.market[level - 1][slot] = room.decks[level - 1].pop() ?? null;
}

// A card on the table: { level, slot } for a face-up one, slot −1 for the top of that level's deck.
function tableCard(room, level, slot) {
  requireThat(integerIn(level, 1, 3) && integerIn(slot, -1, 3), '카드를 골라 주세요.');
  const id = slot < 0 ? room.decks[level - 1].at(-1) : room.market[level - 1][slot];
  requireThat(id != null, slot < 0 ? '그 단계의 카드 더미가 비었습니다.' : '빈 자리입니다.');
  return id;
}

function take(room, player, gems) {
  const problem = takeProblem(room.bank, gems);
  requireThat(!problem, problem);
  for (const color of gems) {
    room.bank[color]--;
    player.tokens[color]++;
  }
  room.last = { seat: room.index, kind: 'take', gems };
  note(room, `${player.name} · 보석 가져오기 ${gemList(gems)}`);
}

function reserve(room, player, level, slot) {
  requireThat(player.reserved.length < reserveLimit, `예약은 ${reserveLimit}장까지만 할 수 있습니다. 예약한 카드를 먼저 사 주세요.`);
  const id = tableCard(room, level, slot);
  const blind = slot < 0;
  if (blind) room.decks[level - 1].pop();
  else refill(room, level, slot);
  player.reserved.push({ card: id, blind });
  const gold = room.bank[GOLD] > 0;
  if (gold) {
    room.bank[GOLD]--;
    player.tokens[GOLD]++;
  }
  room.last = { seat: room.index, kind: 'reserve', card: blind ? null : id, level, slot };
  note(room, `${player.name} · ${blind ? `${level}단계 더미 맨 위 카드` : cardLabel(id)} 예약${gold ? ' · 황금 1개' : ' · 남은 황금 없음'}`);
}

function buy(room, player, input) {
  const fromReserve = input.from === 'reserved';
  let id;
  if (fromReserve) {
    requireThat(integerIn(input.index, 0, player.reserved.length - 1), '살 예약 카드를 골라 주세요.');
    id = player.reserved[input.index].card;
  } else {
    requireThat(Number.isInteger(input.slot) && input.slot >= 0, '살 카드를 골라 주세요.');
    id = tableCard(room, input.level, input.slot);
  }
  const pay = payment(player, id);
  requireThat(pay, '보석이 모자라서 살 수 없습니다.');
  pay.forEach((count, color) => {
    player.tokens[color] -= count;
    room.bank[color] += count;
  });
  if (fromReserve) player.reserved.splice(input.index, 1);
  else refill(room, input.level, input.slot);
  player.cards.push(id);
  room.last = { seat: room.index, kind: 'buy', card: id, ...(!fromReserve && { level: input.level, slot: input.slot }) };
  note(room, `${player.name} · ${cardLabel(id)}${fromReserve ? '(예약)' : ''} 구매 · ${sum(pay) ? countList(pay) + ' 지불' : '보너스로 공짜'}`);
}

// After the action: too many tokens go back first, then a noble may visit (the player picks when more than one could).
function afterAction(room, player, now) {
  if (tokenTotal(player) > tokenLimit) return Object.assign(room, { phase: 'discard', deadline: now + stepTime });
  const ready = room.nobles.filter(id => nobleReady(player, id));
  if (ready.length > 1) return Object.assign(room, { phase: 'noble', choices: ready, deadline: now + stepTime });
  if (ready.length) visit(room, player, ready[0]);
  endTurn(room, now);
}

function visit(room, player, id) {
  room.nobles = room.nobles.filter(noble => noble !== id);
  player.nobles.push(id);
  room.visits++;
  room.lastNoble = { seat: room.index, noble: id };
  note(room, `${player.name} · 귀족 방문! +3점`);
}

function endTurn(room, now) {
  const player = room.players[room.index];
  if (!room.final && points(player) >= winPoints) {
    room.final = true;
    note(room, `${player.name} · ${points(player)}점 달성! 이번 라운드가 끝나면 게임이 끝나요`);
  }
  const next = (room.index + 1) % room.players.length;
  Object.assign(room, { phase: 'turn', choices: null });
  if (next === room.first) {
    if (room.final) return finish(room);
    room.round++;
  }
  room.index = next;
  room.deadline = now + stepTime;
}

// Most points wins; ties go to fewer cards, more nobles, more tokens left, and at last the one who played later.
export function standings(room) {
  const size = room.players.length;
  const key = (player, seat) => [points(player), -player.cards.length, player.nobles.length, tokenTotal(player), (seat - room.first + size) % size];
  return room.players.map((player, seat) => ({ player, key: key(player, seat) }))
    .sort((a, b) => {
      for (let index = 0; index < a.key.length; index++) if (a.key[index] !== b.key[index]) return b.key[index] - a.key[index];
      return 0;
    }).map(entry => entry.player);
}

function finish(room) {
  const order = standings(room);
  order.forEach((player, index) => { player.place = index + 1; });
  const winner = order[0];
  const tied = order[1] && points(order[1]) === points(winner);
  const reason = `${winner.name}님이 ${points(winner)}점으로 승리!${tied ? ' (동점은 카드가 적은 사람이 이겨요)' : ''}`;
  note(room, reason);
  Object.assign(room, { status: 'finished', phase: 'over', index: null, deadline: null, choices: null, winners: [winner.id], endReason: reason });
}

function giveBack(room, player, counts) {
  requireThat(Array.isArray(counts) && counts.length === 6 && counts.every((count, color) => integerIn(count, 0, player.tokens[color])),
    '돌려줄 토큰을 골라 주세요.');
  requireThat(sum(counts) === tokenTotal(player) - tokenLimit, `토큰이 ${tokenLimit}개가 되도록 ${tokenTotal(player) - tokenLimit}개를 돌려주세요.`);
  counts.forEach((count, color) => {
    player.tokens[color] -= count;
    room.bank[color] += count;
  });
  return counts;
}

export function splendorAction(room, player, input, now) {
  requireThat(input.turn === room.turn, '방 상태가 바뀌었습니다. 최신 화면에서 다시 선택해 주세요.', 409);
  const seat = room.players.indexOf(player);
  requireThat(room.phase !== 'over' && seat === room.index, '내 차례가 아닙니다.');
  const { action } = input;
  if (room.phase === 'discard') {
    requireThat(action === 'discard', `토큰이 ${tokenLimit}개를 넘었습니다. 돌려줄 토큰을 먼저 골라 주세요.`);
    note(room, `${player.name} · 토큰 ${tokenLimit}개 초과로 ${countList(giveBack(room, player, input.gems))} 반납`);
    afterAction(room, player, now);
  } else if (room.phase === 'noble') {
    requireThat(action === 'noble' && room.choices.includes(input.noble), '방문할 귀족을 골라 주세요.');
    visit(room, player, input.noble);
    endTurn(room, now);
  } else {
    if (action === 'take') take(room, player, input.gems);
    else if (action === 'reserve') reserve(room, player, input.level, input.slot);
    else if (action === 'buy') buy(room, player, input);
    else {
      requireThat(action === 'pass' && stuck(room, room.decks.map(deck => deck.length), player),'할 수 있는 행동이 있으면 넘길 수 없습니다.');
      room.last = { seat, kind: 'pass' };
      note(room, `${player.name} · 할 수 있는 행동이 없어 차례 넘기기`);
    }
    afterAction(room, player, now);
  }
  room.turn++;
}

// When the clock runs out: the turn passes with no action, surplus tokens go back from the color held most (gold last),
// and the first noble that could come visits.
export function expireSplendor(room, now) {
  const player = room.players[room.index];
  const late = ' (시간 초과)';
  if (room.phase === 'discard') {
    const counts = [0, 0, 0, 0, 0, 0];
    const left = [...player.tokens];
    for (let extra = tokenTotal(player) - tokenLimit; extra > 0; extra--) {
      const color = left.slice(0, GOLD).some(Boolean) ? left.slice(0, GOLD).indexOf(Math.max(...left.slice(0, GOLD))) : GOLD;
      left[color]--;
      counts[color]++;
    }
    giveBack(room, player, counts);
    note(room, `${player.name} · ${countList(counts)} 반납${late}`);
    afterAction(room, player, now);
  } else if (room.phase === 'noble') {
    visit(room, player, room.choices[0]);
    endTurn(room, now);
  } else {
    room.last = { seat: room.index, kind: 'pass' };
    note(room, `${player.name} · 아무것도 하지 못하고 차례가 넘어감${late}`);
    endTurn(room, now);
  }
  room.turn++;
}

// Everyone sees the table, every token, bought card and noble, and the face-up cards that were reserved. A card reserved
// blind from a deck shows only its level to the others until the game is over.
export function splendorView(view, id) {
  const over = view.status === 'finished';
  view.deckCount = (view.decks ?? []).map(deck => deck.length);
  delete view.decks;
  for (const player of view.players) {
    player.bonuses = bonuses(player);
    player.points = points(player);
    for (const entry of player.reserved ?? []) {
      entry.level = cards[entry.card].level;
      if (entry.blind && player.id !== id && !over) delete entry.card;
    }
  }
}
