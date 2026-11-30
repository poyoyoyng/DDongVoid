import assert from 'node:assert/strict';
import test from 'node:test';
import { applyAction, createRoom, expireRoom, roomView } from '../src/games.js';
import { GOLD, cards, nobles, payment, stepTime, takeProblem, toggleGem } from '../public/splendor.js';
import { home, roomPage } from '../public/views.js';
import { guide } from '../public/guide.js';

const players = ['민트', '고양이', '보라', '하늘', '노을'].map((name, index) => ({ id: String(index), name }));
const now = 1_000_000;
const W = 0, U = 1, G = 2, R = 3, K = 4;
// Cards by their place in the list: level 1 black are 0~7, level 1 blue 8~15, white 16~23, green 24~31, red 32~39.
const find = (level, color, points, cost) => cards.find(card => card.level === level && card.color === color && card.points === points &&
  card.cost.every((count, gem) => count === cost[gem])).id;

function table(count = 2) {
  const room = createRoom('room', 'splendor', '보석상', players[0], now);
  const play = (index, input, at = now) => applyAction(room, players[index],
    { turn: room.turn, revision: room.revision, match: room.match, seatEpoch: room.seatEpoch, ...input }, at, () => 0);
  for (let index = 1; index < count; index++) play(index, { action: 'join' });
  for (let index = 0; index < count; index++) play(index, { action: 'ready', ready: true });
  assert.equal(room.status, 'playing');
  return { room, play };
}

test('카드 90장은 단계별로 40·30·20장, 색마다 8·6·4장이고 색마다 비용 모양이 같다', () => {
  assert.equal(cards.length, 90);
  for (const [level, total, each] of [[1, 40, 8], [2, 30, 6], [3, 20, 4]]) {
    const tier = cards.filter(card => card.level === level);
    assert.equal(tier.length, total);
    const shapes = [0, 1, 2, 3, 4].map(color => tier.filter(card => card.color === color)
      .map(card => card.points + ':' + card.cost.filter(Boolean).sort().join('')).sort().join(' '));
    assert.ok(shapes.every(shape => shape.split(' ').length === each));
    assert.equal(new Set(shapes).size, 1);
  }
  assert.equal(nobles.length, 10);
  assert.equal(new Set(nobles.map(String)).size, 10);
  assert.ok(nobles.every(need => need.filter(Boolean).every(count => count === need.find(Boolean)) && [8, 9].includes(need.reduce((a, b) => a + b))));
});

test('2·3·4명이면 색마다 보석 4·5·7개, 황금 5개, 귀족은 인원+1장, 단계마다 4장을 펼친다', () => {
  for (const [count, gems] of [[2, 4], [3, 5], [4, 7]]) {
    const { room } = table(count);
    assert.deepEqual(room.bank, [gems, gems, gems, gems, gems, 5]);
    assert.equal(room.nobles.length, count + 1);
    assert.deepEqual(room.market.map(row => row.length), [4, 4, 4]);
    assert.deepEqual(room.decks.map(deck => deck.length), [36, 26, 16]);
    room.market.forEach((row, index) => assert.ok(row.every(id => cards[id].level === index + 1)));
    assert.equal(new Set([...room.market.flat(), ...room.decks.flat()]).size, 90);
    assert.equal(room.phase, 'turn');
    assert.equal(room.deadline, now + stepTime);
  }
});

test('보석은 다른 색 3개, 4개 이상 남은 색 2개, 남은 색이 적을 때만 그만큼 가져온다', () => {
  const full = [4, 4, 4, 4, 4, 5];
  assert.equal(takeProblem(full, [W, U, G]), null);
  assert.equal(takeProblem(full, [R, R]), null);
  assert.match(takeProblem([3, 4, 4, 4, 4, 5], [W, W]), /4개 이상/);
  assert.match(takeProblem(full, [W, U]), /3개/);
  assert.match(takeProblem(full, [W, W, U]), /서로 다른/);
  assert.match(takeProblem(full, [GOLD]), /골라/);
  assert.equal(takeProblem([0, 0, 2, 1, 0, 5], [G, R]), null);
  assert.equal(takeProblem([0, 0, 0, 3, 0, 5], [R]), null);
  assert.match(takeProblem([0, 0, 0, 3, 0, 5], [U]), /남은 보석/);

  assert.deepEqual(toggleGem(full, [], R), [R]);
  assert.deepEqual(toggleGem(full, [R], R), [R, R]);
  assert.deepEqual(toggleGem(full, [R, R], R), []);
  assert.deepEqual(toggleGem([4, 4, 4, 3, 4, 5], [R], R), []);
  assert.deepEqual(toggleGem(full, [W, U, G], R), [W, U, G]);
  assert.deepEqual(toggleGem(full, [W, U], W), [U]);

  const { room, play } = table();
  play(0, { action: 'take', gems: [W, U, G] });
  assert.deepEqual(room.players[0].tokens, [1, 1, 1, 0, 0, 0]);
  assert.deepEqual(room.bank, [3, 3, 3, 4, 4, 5]);
  assert.equal(room.index, 1);
  assert.throws(() => play(1, { action: 'take', gems: [W, W] }), /4개 이상/);
  play(1, { action: 'take', gems: [R, R] });
  assert.deepEqual(room.players[1].tokens, [0, 0, 0, 2, 0, 0]);
  assert.throws(() => play(1, { action: 'take', gems: [K, K] }), /내 차례/);
});

test('카드는 보너스만큼 깎고, 모자란 보석은 황금으로 내며, 빈자리는 같은 단계 더미에서 채운다', () => {
  const { room, play } = table();
  const id = find(1, K, 0, [1, 1, 1, 1, 0]);
  const me = room.players[0];
  me.cards = [find(1, W, 0, [0, 1, 1, 1, 1])];
  me.tokens = [0, 1, 0, 1, 0, 1];
  assert.deepEqual(payment(me, id), [0, 1, 0, 1, 0, 1]);
  me.tokens = [0, 1, 0, 0, 0, 0];
  assert.equal(payment(me, id), null);
  me.tokens = [0, 1, 0, 1, 0, 1];
  room.market[0][2] = id;
  const next = room.decks[0].at(-1);
  play(0, { action: 'buy', from: 'market', level: 1, slot: 2 });
  assert.deepEqual(me.tokens, [0, 0, 0, 0, 0, 0]);
  assert.equal(room.bank[GOLD], 6);
  assert.equal(me.cards.at(-1), id);
  assert.equal(room.market[0][2], next);
  assert.equal(room.last.kind, 'buy');

  room.players[1].tokens = [0, 0, 0, 0, 0, 0];
  room.market[0][0] = find(1, U, 0, [0, 0, 0, 0, 3]);
  assert.throws(() => play(1, { action: 'buy', from: 'market', level: 1, slot: 0 }), /모자라/);
});

test('예약은 3장까지, 황금 1개를 받고, 더미에서 안 보고 예약한 카드는 다른 사람에게 단계만 보인다', () => {
  const { room, play } = table();
  const me = room.players[0];
  const top = room.decks[2].at(-1);
  play(0, { action: 'reserve', level: 3, slot: -1 });
  assert.deepEqual(me.reserved, [{ card: top, blind: true }]);
  assert.equal(me.tokens[GOLD], 1);
  assert.equal(room.bank[GOLD], 4);
  assert.equal(room.decks[2].length, 15);
  const theirs = roomView(room, '1').players[0].reserved[0];
  assert.deepEqual(theirs, { blind: true, level: 3 });
  assert.equal(roomView(room, '0').players[0].reserved[0].card, top);
  assert.equal(roomView(room, '1').deckCount[2], 15);
  assert.equal(roomView(room, '1').decks, undefined);

  play(1, { action: 'take', gems: [W, U, G] });
  const faceUp = room.market[1][1];
  play(0, { action: 'reserve', level: 2, slot: 1 });
  assert.equal(roomView(room, '1').players[0].reserved[1].card, faceUp);
  assert.notEqual(room.market[1][1], faceUp);
  play(1, { action: 'take', gems: [W, U, G] });
  room.bank[GOLD] = 0;
  play(0, { action: 'reserve', level: 1, slot: 0 });
  assert.equal(me.tokens[GOLD], 2);
  play(1, { action: 'take', gems: [R, K, W] });
  assert.throws(() => play(0, { action: 'reserve', level: 1, slot: 1 }), /3장까지/);

  // A reserved card is bought from the reserve, and the hidden card shows to everyone once it is bought.
  me.tokens = [7, 7, 7, 7, 7, 2];
  play(0, { action: 'buy', from: 'reserved', index: 0 });
  assert.equal(me.reserved.length, 2);
  assert.ok(me.cards.includes(top));
});

test('토큰이 10개를 넘으면 넘친 만큼 정확히 골라 돌려주고, 시간이 지나면 가장 많은 색부터 돌려준다', () => {
  const { room, play } = table();
  const me = room.players[0];
  me.tokens = [3, 3, 2, 0, 0, 2];
  play(0, { action: 'take', gems: [W, U, G] });
  assert.equal(room.phase, 'discard');
  assert.equal(room.index, 0);
  assert.throws(() => play(0, { action: 'take', gems: [R, K, W] }), /돌려줄/);
  assert.throws(() => play(0, { action: 'discard', gems: [1, 0, 0, 0, 0, 0] }), /3개를 돌려주세요/);
  assert.throws(() => play(0, { action: 'discard', gems: [0, 0, 0, 3, 0, 0] }), /골라/);
  play(0, { action: 'discard', gems: [1, 1, 0, 0, 0, 1] });
  assert.deepEqual(me.tokens, [3, 3, 3, 0, 0, 1]);
  assert.equal(room.index, 1);

  const other = room.players[1];
  other.tokens = [4, 2, 2, 1, 0, 1];
  play(1, { action: 'take', gems: [R, K, G] });
  assert.equal(room.phase, 'discard');
  assert.ok(expireRoom(room, room.deadline));
  assert.deepEqual(other.tokens, [2, 2, 2, 2, 1, 1]);
  assert.equal(room.index, 0);
});

test('귀족은 차례가 끝날 때 카드 보너스로 찾아오고, 여럿이면 한 명을 고른다', () => {
  const { room, play } = table();
  const me = room.players[0];
  const boughtWhite = cards.filter(card => card.level === 1 && card.color === W).slice(0, 4).map(card => card.id);
  const boughtBlue = cards.filter(card => card.level === 1 && card.color === U).slice(0, 4).map(card => card.id);
  room.nobles = [9, 2];
  me.cards = [...boughtWhite, ...boughtBlue.slice(0, 3)];
  me.tokens = [9, 0, 0, 0, 0, 0];
  play(0, { action: 'take', gems: [U, G, R] });
  assert.equal(room.phase, 'discard');
  play(0, { action: 'discard', gems: [2, 0, 0, 0, 0, 0] });
  assert.equal(me.nobles.length, 0);
  play(1, { action: 'take', gems: [W, U, G] });

  // Buying the fourth blue card meets noble 9 (white 4 · blue 4).
  room.market[0][0] = boughtBlue[3];
  me.tokens = [...cards[boughtBlue[3]].cost, 0];
  play(0, { action: 'buy', from: 'market', level: 1, slot: 0 });
  assert.deepEqual(me.nobles, [9]);
  assert.deepEqual(room.nobles, [2]);
  assert.equal(room.visits, 1);
  assert.equal(roomView(room, '1').players[0].points, 3);

  // Two nobles ready at once: the player picks one, the other stays for later.
  const other = room.players[1];
  other.cards = [...boughtWhite, ...cards.filter(card => card.level === 1 && card.color === K).slice(0, 4).map(card => card.id),
    ...cards.filter(card => card.level === 1 && card.color === R).slice(0, 3).map(card => card.id)];
  room.nobles = [2, 1];
  other.tokens = [0, 0, 0, 0, 0, 0];
  play(1, { action: 'take', gems: [W, U, G] });
  assert.equal(room.phase, 'noble');
  assert.deepEqual(room.choices, [2, 1]);
  assert.throws(() => play(1, { action: 'noble', noble: 5 }), /귀족/);
  play(1, { action: 'noble', noble: 1 });
  assert.deepEqual(other.nobles, [1]);
  assert.deepEqual(room.nobles, [2]);
  assert.equal(room.index, 0);
});

test('15점을 넘기면 그 라운드를 끝까지 하고, 동점이면 카드가 적은 사람이 이긴다', () => {
  const { room, play } = table(3);
  const [first, second, third] = room.players;
  const fives = cards.filter(card => card.points === 5).map(card => card.id);
  const fours = cards.filter(card => card.points === 4).map(card => card.id);
  second.cards = [fives[0], fours[0], fours[1], 0];
  room.market[2][0] = fives[1];
  play(0, { action: 'take', gems: [W, U, G] });
  second.tokens = [...cards[fives[1]].cost, 0];
  play(1, { action: 'buy', from: 'market', level: 3, slot: 0 });
  assert.equal(room.final, true);
  assert.equal(room.status, 'playing');
  assert.equal(room.index, 2);

  // The last seat ties at 18 points with fewer cards and wins.
  third.cards = [fives[2], fives[3], fours[2]];
  room.market[2][1] = fours[3];
  third.tokens = [...cards[fours[3]].cost, 0];
  play(2, { action: 'buy', from: 'market', level: 3, slot: 1 });
  assert.equal(room.status, 'finished');
  assert.deepEqual(room.winners, [third.id]);
  assert.equal(third.place, 1);
  assert.equal(second.place, 2);
  assert.equal(first.place, 3);
  assert.match(room.endReason, /18점/);
});

test('동점이 끝까지 같으면 순서가 늦은 사람이 이긴다', () => {
  const { room, play } = table(2);
  const fives = cards.filter(card => card.points === 5).map(card => card.id);
  room.players[0].cards = fives.slice(0, 3);
  room.players[1].cards = fives.slice(2, 5);
  play(0, { action: 'take', gems: [W, U, G] });
  assert.equal(room.final, true);
  play(1, { action: 'take', gems: [R, K, W] });
  // Both have 15 points, 3 cards, no noble and 3 tokens: the later seat wins.
  assert.equal(room.status, 'finished');
  assert.deepEqual(room.winners, ['1']);
  assert.match(room.endReason, /동점/);
});

test('시간이 지나면 차례가 넘어가고, 할 게 없을 때만 넘길 수 있다', () => {
  const { room, play } = table();
  assert.throws(() => play(0, { action: 'pass' }), /넘길 수 없습니다/);
  assert.equal(expireRoom(room, now + stepTime - 1), false);
  assert.ok(expireRoom(room, now + stepTime));
  assert.equal(room.index, 1);
  assert.match(room.log.at(-1), /시간 초과/);
  room.bank = [0, 0, 0, 0, 0, 2];
  room.players[1].reserved = [{ card: 0, blind: false }, { card: 1, blind: false }, { card: 2, blind: false }];
  play(1, { action: 'pass' });
  assert.equal(room.index, 0);
});

test('선 플레이어가 다시 돌아오면 라운드가 올라간다', () => {
  const { room, play } = table(2);
  assert.equal(room.round, 1);
  play(0, { action: 'take', gems: [W, U, G] });
  play(1, { action: 'take', gems: [W, U, G] });
  assert.equal(room.round, 2);
  assert.equal(room.index, 0);
});

test('홈·게임방·게임설명 화면을 그린다', () => {
  assert.match(home(), /스플렌더/);
  const { room, play } = table(3);
  room.players[0].reserved = [{ card: room.decks[0].pop(), blind: true }];
  const mine = roomPage(roomView(room, '0'), '0', { connected: true, held: [], sp: { turn: room.turn, gems: [W, U], card: null, back: [0, 0, 0, 0, 0, 0] } });
  assert.match(mine, /보석 가져오기/);
  assert.match(mine, /data-sp-gem="0"/);
  assert.match(mine, /data-sp-card="m:3:0"/);
  assert.match(mine, /data-sp-card="r:0"/);
  const picked = roomPage(roomView(room, '0'), '0', { connected: true, held: [], sp: { turn: room.turn, gems: [], card: 'm:1:0', back: [0, 0, 0, 0, 0, 0] } });
  assert.match(picked, /예약하기/);
  assert.match(picked, /구매/);
  const watcher = roomPage(roomView(room, '1'), '1', { connected: true, held: [] });
  assert.doesNotMatch(watcher, /data-sp-gem/);
  assert.match(watcher, /님이 행동을 고르는 중/);
  assert.match(watcher, /1단계 카드 더미/);
  play(0, { action: 'take', gems: [W, U, G] });
  const page = guide('splendor');
  assert.match(page, /스플렌더 쉽게 배우기/);
  assert.match(page, /나무위키/);
});
