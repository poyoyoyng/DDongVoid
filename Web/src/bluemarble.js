import {
  COLUMBIA, ISLAND, SPACE, START, buildable, emptyEstate, estateValue, fundFee, islandTurns, keys, maxRounds,
  ownable, partNames, roundWarnings, roundsLeft, saleValue, salary, spaceFee, spaces, startMoney, toll, turnTime, won,
} from '../public/bluemarble.js';
import { requireThat } from './http.js';

const integerIn = (value, first, last) => Number.isInteger(value) && value >= first && value <= last;
const nameOf = pos => spaces[pos].name;
const alive = room => room.players.filter(player => !player.bankrupt);

function note(room, text) {
  room.log = [...(room.log ?? []), text].slice(-50);
}

// What just happened, told in big letters in the middle of the board: whose, what, and the money in (+) or out (-).
// at is how many moves of the walk had been made, so the board tells it once the walking pawn has got there.
function tell(room, seat, text, amount = 0) {
  room.news = [...(room.news ?? []), { seat, text, amount, at: room.walk?.moves.length ?? 0 }].slice(-6);
}

function shuffle(items, random) {
  for (let index = items.length - 1; index > 0; index--) {
    const other = random(index + 1);
    [items[index], items[other]] = [items[other], items[index]];
  }
  return items;
}

export function startBluemarble(room, random, now) {
  const money = startMoney(room.players.length);
  room.players.forEach(player => Object.assign(player, {
    money, pos: START, island: 0, bankrupt: false, space: false, freeRide: false, keys: [],
  }));
  Object.assign(room, {
    phase: 'roll', index: 0, round: 1, dice: null, doubles: 0, again: false, stop: false, fund: 0, pending: null,
    estates: spaces.map((_, pos) => ownable(pos) ? emptyEstate() : null),
    keyDeck: shuffle(keys.map((_, card) => card), random), drawn: null, walk: null, news: [], result: null, log: [],
    deadline: now + turnTime,
  });
  note(room, `게임 시작 · 모두 ${won(money)}씩 · ${room.players[0].name}부터`);
}

// Money changes hands. to is a seat, 'bank' or 'fund'. A debtor short of cash stops in the debt phase to pick which
// lots to sell to the bank at half price, or to give up (resign) when even selling everything would not cover it;
// then says how the move goes on after paying. Returns true while waiting for that choice.
function charge(room, seat, amount, to, reason, then = null) {
  const player = room.players[seat];
  if (amount <= 0 || player.bankrupt) return false;
  if (player.money < amount) {
    note(room, `${player.name} · ${reason} ${won(amount)}을 낼 돈이 모자랍니다`);
    tell(room, seat, '돈이 모자라요 💸');
    return wait(room, 'debt', { amount, to, reason, then });
  }
  pay(room, seat, amount, to, reason);
  return false;
}

// Giving up on a debt: every lot goes to the bank at half price and the owner gets as much of the debt as that covers.
function giveUp(room, seat) {
  const player = room.players[seat];
  const { amount, to, reason } = room.pending;
  for (const pos of owned(room, seat)) sell(room, seat, pos);
  note(room, `${player.name} · 땅을 모두 팔아 ${reason} ${won(transfer(room, seat, amount, to))}을 내고 포기`);
}

// Pays as much of amount as the player has; returns what was paid.
function transfer(room, seat, amount, to) {
  const player = room.players[seat];
  const paid = Math.min(player.money, amount);
  player.money -= paid;
  if (to === 'fund') room.fund += paid;
  // An owner who went out while the debtor was choosing gets nothing; the money goes to the bank.
  else if (to !== 'bank' && !room.players[to].bankrupt) room.players[to].money += paid;
  return paid;
}

function pay(room, seat, amount, to, reason) {
  const player = room.players[seat];
  if (transfer(room, seat, amount, to) < amount) {
    note(room, `${player.name} · ${reason} ${won(amount)}을 다 내지 못해 파산!`);
    tell(room, seat, '돈이 모자라 파산! 💸');
    bankrupt(room, seat);
  }
}

// Sells the picked lots (or, when the clock ran out, the cheapest first), pays the debt and goes on with the move.
// Only the clock can bring this here with lots that do not cover the debt; then the debtor goes bankrupt.
function settleDebt(room, seat, lots) {
  const player = room.players[seat];
  const { amount, to, reason, then } = room.pending;
  for (const pos of lots) {
    const price = sell(room, seat, pos);
    note(room, `${player.name} · 돈이 모자라 ${nameOf(pos)}을(를) 은행에 ${won(price)}에 팔았습니다`);
    tell(room, seat, `${nameOf(pos)} 팔기`, price);
  }
  if (player.money < amount) liquidate(room, seat, amount);
  // Whoever charged already told the amount; this only says it has now been paid.
  tell(room, seat, `${reason} ${won(amount)} 냈어요`);
  pay(room, seat, amount, to, reason);
  room.pending = null;
  if (player.bankrupt || !then) return settle(room);
  // The pawn sets off again from where it stopped, so the board walks this part as a new walk.
  room.walk = { id: room.turn, moves: [] };
  room.news = [];
  if (then.kind === 'travel') {
    note(room, `${player.name} · 🚀 ${nameOf(then.to)}(으)로 우주여행`);
    tell(room, seat, `🚀 ${nameOf(then.to)}(으)로 우주여행`);
    advance(room, seat, then.to, { kind: 'fly' });
  } else {
    advance(room, seat, then.to);
  }
  if (!land(room, seat)) settle(room);
}

function owned(room, seat) {
  return room.estates.flatMap((estate, pos) => estate?.owner === seat ? [pos] : []);
}

function sell(room, seat, pos) {
  const estate = room.estates[pos];
  const price = saleValue(pos, estate);
  room.players[seat].money += price;
  room.estates[pos] = emptyEstate();
  return price;
}

function liquidate(room, seat, amount) {
  const player = room.players[seat];
  const lots = owned(room, seat).sort((a, b) => saleValue(a, room.estates[a]) - saleValue(b, room.estates[b]));
  for (const pos of lots) {
    if (player.money >= amount) break;
    const price = sell(room, seat, pos);
    note(room, `${player.name} · 돈이 모자라 ${nameOf(pos)}을(를) 은행에 ${won(price)}에 팔았습니다`);
    tell(room, seat, `돈이 모자라 ${nameOf(pos)} 팔기`, price);
  }
}

// A bankrupt player leaves the game; their lots go back to the bank and kept keys back under the deck.
function bankrupt(room, seat) {
  const player = room.players[seat];
  for (const pos of owned(room, seat)) room.estates[pos] = emptyEstate();
  room.keyDeck.push(...player.keys);
  Object.assign(player, { bankrupt: true, money: 0, keys: [], island: 0, space: false, freeRide: false, rank: alive(room).length });
  const left = alive(room);
  if (left.length <= 1) finish(room, left, left.length ? `${left[0].name}님만 남았습니다 · 최후의 승자!` : '모두 파산했습니다');
}

export const assets = (room, seat) => room.players[seat].money +
  owned(room, seat).reduce((total, pos) => total + estateValue(pos, room.estates[pos]), 0);

function finish(room, winners, reason) {
  note(room, reason);
  room.result = { assets: room.players.map((player, seat) => player.bankrupt ? 0 : assets(room, seat)) };
  Object.assign(room, {
    phase: 'over', status: 'finished', index: null, deadline: null, pending: null,
    winners: winners.map(player => player.id), endReason: reason,
  });
}

// Every move of one roll or flight in order, so the board can walk the pawn along them: forward and back go one space
// at a time, a lap goes all the way round, and fly jumps straight there (무인도, 우주여행). id tells one walk from the next.
function track(room, seat, from, to, kind) {
  room.walk.moves.push({ seat, from, to, kind });
}

// Moves forward to a space; passing or landing on 출발 pays the salary.
function advance(room, seat, to, { pay = true, kind = 'forward' } = {}) {
  const player = room.players[seat];
  const from = player.pos;
  const steps = (to - from + 40) % 40;
  player.pos = to;
  track(room, seat, from, to, kind);
  if (pay && steps && from + steps >= 40) {
    player.money += salary;
    note(room, `${player.name} · 출발을 지나 월급 ${won(salary)}`);
    tell(room, seat, '출발을 지나 월급', salary);
  }
}

function sendToIsland(room, seat) {
  const player = room.players[seat];
  track(room, seat, player.pos, ISLAND, 'fly');
  player.pos = ISLAND;
  player.island = islandTurns;
  room.stop = true;
}

// What happens on the space the current player stands on. Returns true when the player must now decide something.
function land(room, seat) {
  const player = room.players[seat];
  const pos = player.pos;
  const space = spaces[pos];
  if (ownable(pos)) {
    const estate = room.estates[pos];
    if (estate.owner === null) {
      tell(room, seat, `${space.name} 도착 · 주인 없는 땅`);
      if (player.money >= space.price) return wait(room, 'buy', { pos });
      note(room, `${player.name} · ${space.name} 도착 · 돈이 모자라 살 수 없어요`);
      return false;
    }
    if (estate.owner === seat) {
      tell(room, seat, `내 땅 ${space.name} 도착`);
      const cheapest = Math.min(...buildable(pos, estate).map(part => space.cost[part]));
      if (player.money >= cheapest) return wait(room, 'build', { pos });
      note(room, `${player.name} · 내 땅 ${space.name} 도착`);
      return false;
    }
    const amount = toll(pos, estate);
    const caught = `${room.players[estate.owner].name}님의 ${space.name}에 걸렸다!`;
    if (player.keys.some(card => keys[card].type === 'pass')) {
      tell(room, seat, caught);
      return wait(room, 'toll', { pos, amount, to: estate.owner });
    }
    tell(room, seat, caught + ' 통행료', -amount);
    note(room, `${player.name} → ${room.players[estate.owner].name} · ${space.name} 통행료 ${won(amount)}`);
    return charge(room, seat, amount, estate.owner, '통행료');
  }
  switch (space.kind) {
    case 'key':
      return drawKey(room, seat);
    case 'island':
      note(room, `${player.name} · 무인도에 갇혔어요 (${islandTurns}턴)`);
      tell(room, seat, '무인도에 갇혔다! 🏝️');
      sendToIsland(room, seat);
      return false;
    case 'fund':
      note(room, `${player.name} · 사회복지기금 ${won(room.fund)} 받기`);
      tell(room, seat, '사회복지기금 받기', room.fund);
      player.money += room.fund;
      room.fund = 0;
      return false;
    case 'donate':
      note(room, `${player.name} · 사회복지기금 ${won(fundFee)} 내기`);
      tell(room, seat, '사회복지기금 내기', -fundFee);
      return charge(room, seat, fundFee, 'fund', '사회복지기금');
    case 'space':
      note(room, `${player.name} · 우주여행 정거장 도착 · 다음 차례에 원하는 곳으로 가요`);
      tell(room, seat, '우주여행 정거장 도착 🚀');
      player.space = true;
      room.stop = true;
      return false;
    default:
      return false;
  }
}

function wait(room, phase, pending) {
  room.phase = phase;
  room.pending = pending;
  room.deadline = room.now + turnTime;
  return true;
}

function drawKey(room, seat) {
  const player = room.players[seat];
  const card = room.keyDeck.shift();
  const info = keys[card];
  room.drawn = { card, seat, turn: room.turn };
  note(room, `${player.name} · 황금열쇠 「${info.name}」 ${info.text}`);
  tell(room, seat, `🔑 황금열쇠 「${info.name}」`, info.type === 'gain' ? info.amount : info.type === 'pay' ? -info.amount : 0);
  if (info.keep) player.keys.push(card);
  else room.keyDeck.push(card);
  switch (info.type) {
    case 'sale': {
      const lots = owned(room, seat);
      if (!lots.length) {
        note(room, '팔 땅이 없어서 그냥 넘어갑니다');
        return false;
      }
      const pos = lots.reduce((best, candidate) => estateValue(candidate, room.estates[candidate]) > estateValue(best, room.estates[best]) ? candidate : best);
      const price = sell(room, seat, pos);
      note(room, `${nameOf(pos)}을(를) ${won(price)}에 팔았습니다`);
      tell(room, seat, `${nameOf(pos)} 반값에 팔기`, price);
      return false;
    }
    case 'levy': {
      const amount = owned(room, seat).reduce((total, pos) =>
        total + Object.entries(info.rates).reduce((sum, [part, rate]) => sum + room.estates[pos][part] * rate, 0), 0);
      note(room, amount ? `${player.name} · ${info.name} ${won(amount)}` : '건물이 없어서 낼 돈이 없어요');
      tell(room, seat, amount ? '건물 수만큼 세금' : '건물이 없어 세금 없음', -amount);
      return charge(room, seat, amount, 'bank', info.name);
    }
    case 'back':
      player.pos = (player.pos - info.steps + 40) % 40;
      track(room, seat, (player.pos + info.steps) % 40, player.pos, 'back');
      return land(room, seat);
    case 'go':
      advance(room, seat, info.to);
      return land(room, seat);
    case 'island':
      sendToIsland(room, seat);
      return false;
    case 'world':
      player.money += salary + room.fund;
      note(room, `${player.name} · 한 바퀴 돌아 월급 ${won(salary)}과 사회복지기금 ${won(room.fund)} 받기`);
      tell(room, seat, '한 바퀴 돌아 월급과 사회복지기금', salary + room.fund);
      room.fund = 0;
      track(room, seat, player.pos, player.pos, 'lap');
      return false;
    case 'space':
      advance(room, seat, SPACE);
      player.space = true;
      player.freeRide = true;
      room.stop = true;
      return false;
    case 'ride': {
      const estate = room.estates[info.via];
      if (estate.owner !== null && estate.owner !== seat) {
        note(room, `${player.name} → ${room.players[estate.owner].name} · ${nameOf(info.via)} 탑승료 ${won(spaces[info.via].toll)}`);
        tell(room, seat, `${room.players[estate.owner].name}님의 ${nameOf(info.via)} 탑승료`, -spaces[info.via].toll);
        if (charge(room, seat, spaces[info.via].toll, estate.owner, '탑승료', { kind: 'ride', to: info.to })) return true;
      }
      advance(room, seat, info.to);
      return land(room, seat);
    }
    case 'gain':
      player.money += info.amount;
      return false;
    case 'pay':
      return charge(room, seat, info.amount, 'bank', info.name);
    case 'gift': {
      let total = 0;
      for (const [other, giver] of room.players.entries()) {
        if (other === seat || giver.bankrupt) continue;
        const paid = Math.min(giver.money, info.amount);
        giver.money -= paid;
        player.money += paid;
        total += paid;
      }
      tell(room, seat, '모두에게 축하금 받기', total);
      return false;
    }
    default:
      return false;
  }
}

// After a move is settled: doubles roll again, anything else hands the dice on.
function settle(room) {
  if (room.status !== 'playing') return;
  room.pending = null;
  const player = room.players[room.index];
  if (!player.bankrupt && room.again && !room.stop) {
    room.phase = 'roll';
    room.deadline = room.now + turnTime;
    return;
  }
  nextPlayer(room);
}

function nextPlayer(room) {
  const size = room.players.length;
  let next = room.index;
  do { next = (next + 1) % size; } while (room.players[next].bankrupt);
  if (next <= room.index) room.round++;
  if (room.round > maxRounds) {
    const totals = room.players.map((player, seat) => player.bankrupt ? -1 : assets(room, seat));
    const best = Math.max(...totals);
    const winners = room.players.filter((_, seat) => totals[seat] === best);
    return finish(room, winners, `${maxRounds}라운드 끝 · 총자산 ${won(best)} · ` +
      (winners.length > 1 ? '공동 1위!' : `${winners[0].name}님 승리!`));
  }
  if (next <= room.index && roundWarnings.includes(roundsLeft(room.round))) note(room, `⏳ ${roundsLeft(room.round)}턴 남았습니다!`);
  Object.assign(room, { index: next, doubles: 0, again: false, stop: false, pending: null, deadline: room.now + turnTime });
  room.phase = room.players[next].space ? 'space' : 'roll';
}

function rollDice(room, seat, random) {
  const player = room.players[seat];
  const dice = [random(6) + 1, random(6) + 1];
  const double = dice[0] === dice[1];
  const sum = dice[0] + dice[1];
  room.dice = dice;
  room.walk = { id: room.turn, moves: [] };
  room.news = [];
  const told = `🎲 ${dice[0]} + ${dice[1]} = ${sum}`;
  room.stop = false;
  room.again = false;
  if (player.island) {
    if (double) {
      note(room, `${player.name} · 🎲 ${dice.join('·')} 더블! 무인도 탈출`);
      tell(room, seat, told + ' 더블! 무인도 탈출');
      player.island = 0;
    } else if (--player.island) {
      note(room, `${player.name} · 🎲 ${dice.join('·')} · 무인도에 남아요 (남은 ${player.island}턴)`);
      tell(room, seat, told + ` · 무인도에 남아요 (남은 ${player.island}턴)`);
      return settle(room);
    } else {
      note(room, `${player.name} · 🎲 ${dice.join('·')} · 무인도에서 ${islandTurns}턴을 채우고 나갑니다`);
      tell(room, seat, told + ' · 무인도에서 나가요');
    }
  } else {
    room.doubles = double ? room.doubles + 1 : 0;
    if (room.doubles >= 3) {
      note(room, `${player.name} · 🎲 ${dice.join('·')} 더블 3번! 무인도로 갑니다`);
      tell(room, seat, told + ' 더블 3번! 무인도로');
      sendToIsland(room, seat);
      return settle(room);
    }
    room.again = double;
    note(room, `${player.name} · 🎲 ${dice.join('·')}${double ? ' 더블! 한 번 더' : ''}`);
    tell(room, seat, told + (double ? ' 더블! 한 번 더' : ''));
  }
  advance(room, seat, (player.pos + sum) % 40);
  if (!land(room, seat)) settle(room);
}

function travel(room, seat, to) {
  const player = room.players[seat];
  requireThat(integerIn(to, 0, 39) && to !== SPACE, '우주여행으로 갈 칸을 골라 주세요.');
  player.space = false;
  room.dice = null;
  room.walk = { id: room.turn, moves: [] };
  room.news = [];
  room.again = false;
  room.stop = false;
  const owner = room.estates[COLUMBIA].owner;
  if (player.freeRide) note(room, `${player.name} · 우주여행 초대권으로 컬럼비아호 무료 탑승`);
  else if (owner !== null && owner !== seat) {
    note(room, `${player.name} → ${room.players[owner].name} · 컬럼비아호 탑승료 ${won(spaceFee)}`);
    tell(room, seat, `${room.players[owner].name}님의 컬럼비아호 탑승료`, -spaceFee);
    if (charge(room, seat, spaceFee, owner, '컬럼비아호 탑승료', { kind: 'travel', to })) return;
  }
  player.freeRide = false;
  note(room, `${player.name} · 🚀 ${nameOf(to)}(으)로 우주여행`);
  tell(room, seat, `🚀 ${nameOf(to)}(으)로 우주여행`);
  advance(room, seat, to, { kind: 'fly' });
  if (!land(room, seat)) settle(room);
}

function useKey(player, type, room) {
  const card = player.keys.find(candidate => keys[candidate].type === type);
  player.keys.splice(player.keys.indexOf(card), 1);
  room.keyDeck.push(card);
}

function act(room, seat, input, random) {
  const player = room.players[seat];
  const pending = room.pending;
  switch (input.action) {
    case 'roll':
      requireThat(room.phase === 'roll', '지금은 주사위를 굴릴 때가 아닙니다.');
      return rollDice(room, seat, random);
    case 'escape':
      requireThat(room.phase === 'roll' && player.island && player.keys.some(card => keys[card].type === 'escape'), '쓸 수 있는 무인도 탈출권이 없습니다.');
      useKey(player, 'escape', room);
      player.island = 0;
      note(room, `${player.name} · 무인도 탈출권으로 탈출!`);
      tell(room, seat, '무인도 탈출권으로 탈출!');
      return;
    case 'sell': {
      const pos = input.pos;
      requireThat(room.phase === 'roll' && integerIn(pos, 0, 39) && room.estates[pos]?.owner === seat, '팔 수 있는 내 땅을 골라 주세요.');
      const price = sell(room, seat, pos);
      note(room, `${player.name} · ${nameOf(pos)}을(를) 은행에 ${won(price)}에 팔았습니다`);
      tell(room, seat, `${nameOf(pos)} 은행에 팔기`, price);
      return;
    }
    case 'travel':
      requireThat(room.phase === 'space', '지금은 우주여행을 할 때가 아닙니다.');
      return travel(room, seat, input.to);
    case 'buy': {
      requireThat(room.phase === 'buy', '지금은 땅을 살 때가 아닙니다.');
      const space = spaces[pending.pos];
      requireThat(player.money >= space.price, '돈이 모자랍니다.');
      player.money -= space.price;
      room.estates[pending.pos].owner = seat;
      note(room, `${player.name} · ${space.name} 구입 (${won(space.price)})`);
      tell(room, seat, `${space.name} 땅 구입! 🚩`, -space.price);
      return settle(room);
    }
    case 'build': {
      requireThat(room.phase === 'build', '지금은 건물을 지을 때가 아닙니다.');
      const estate = room.estates[pending.pos];
      const space = spaces[pending.pos];
      const part = input.part;
      requireThat(buildable(pending.pos, estate).includes(part), '더 지을 수 없는 건물입니다.');
      requireThat(player.money >= space.cost[part], '돈이 모자랍니다.');
      player.money -= space.cost[part];
      estate[part]++;
      note(room, `${player.name} · ${space.name}에 ${partNames[part]} 짓기 (${won(space.cost[part])})`);
      tell(room, seat, `${space.name}에 ${partNames[part]} 짓기 🏠`, -space.cost[part]);
      const more = buildable(pending.pos, estate).some(next => player.money >= space.cost[next]);
      if (!more) settle(room);
      return;
    }
    case 'skip':
      requireThat(room.phase === 'buy' || room.phase === 'build', '넘길 것이 없습니다.');
      if (room.phase === 'buy') {
        note(room, `${player.name} · ${nameOf(pending.pos)} 사지 않기`);
        tell(room, seat, `${nameOf(pending.pos)} 사지 않기`);
      }
      return settle(room);
    case 'toll': {
      requireThat(room.phase === 'toll', '지금은 통행료를 낼 때가 아닙니다.');
      const owner = room.players[pending.to];
      if (input.pass) {
        requireThat(player.keys.some(card => keys[card].type === 'pass'), '우대권이 없습니다.');
        useKey(player, 'pass', room);
        note(room, `${player.name} · 우대권으로 ${owner.name}님의 ${nameOf(pending.pos)} 통행료 면제`);
        tell(room, seat, '우대권으로 통행료 면제! 🎫');
      } else {
        note(room, `${player.name} → ${owner.name} · ${nameOf(pending.pos)} 통행료 ${won(pending.amount)}`);
        tell(room, seat, '통행료 내기', -pending.amount);
        if (charge(room, seat, pending.amount, pending.to, '통행료')) return;
      }
      return settle(room);
    }
    case 'debt': {
      requireThat(room.phase === 'debt', '지금은 땅을 팔 때가 아닙니다.');
      const lots = input.lots;
      requireThat(Array.isArray(lots) && new Set(lots).size === lots.length &&
        lots.every(pos => integerIn(pos, 0, 39) && room.estates[pos]?.owner === seat), '팔 수 있는 내 땅을 골라 주세요.');
      const raised = lots.reduce((total, pos) => total + saleValue(pos, room.estates[pos]), 0);
      requireThat(player.money + raised >= pending.amount, '아직 돈이 모자랍니다. 팔 땅을 더 골라 주세요.');
      return settleDebt(room, seat, lots);
    }
    default:
      requireThat(false, '알 수 없는 행동입니다.');
  }
}

export function bluemarbleAction(room, player, input, now, random) {
  requireThat(input.turn === room.turn, '방 상태가 바뀌었습니다. 최신 화면에서 다시 선택해 주세요.', 409);
  const seat = room.players.indexOf(player);
  requireThat(!player.bankrupt, '파산해서 게임에서 빠졌습니다.');
  room.now = now;
  if (input.action === 'resign') {
    const current = seat === room.index;
    if (current && room.phase === 'debt') giveUp(room, seat);
    note(room, `${player.name} · 파산 선언`);
    tell(room, seat, '파산 선언 🏳️');
    bankrupt(room, seat);
    if (room.status === 'playing' && current) nextPlayer(room);
  } else {
    requireThat(room.phase !== 'over' && seat === room.index, '내 차례가 아닙니다.');
    act(room, seat, input, random);
  }
  room.turn++;
  delete room.now;
}

// When the clock runs out the game plays the safe choice: roll, pass on buying or building, pay the toll, fly to 출발,
// sell the cheapest lots to cover a debt (or go bankrupt when they cannot).
export function expireBluemarble(room, now, random) {
  room.now = now;
  const seat = room.index;
  const player = room.players[seat];
  note(room, `${player.name} · 시간 초과`);
  tell(room, seat, '시간 초과 ⏰');
  if (room.phase === 'roll') rollDice(room, seat, random);
  else if (room.phase === 'space') travel(room, seat, START);
  else if (room.phase === 'toll') act(room, seat, { action: 'toll', pass: player.money < room.pending.amount }, random);
  else if (room.phase === 'debt') settleDebt(room, seat, []);
  else settle(room);
  room.turn++;
  delete room.now;
}

export function bluemarbleView(view) {
  view.keyCount = view.keyDeck?.length ?? 0;
  delete view.keyDeck;
}
