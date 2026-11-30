// 스플렌더 (Splendor, Marc André · Space Cowboys 2014): 2~4 gem merchants take gem tokens, buy development cards whose
// bonuses discount later cards, and draw nobles to reach 15 prestige points.
// Rules follow 나무위키's base game: per color 4 tokens for 2 players, 5 for 3 and 7 for 4, always 5 gold; players + 1 nobles;
// a turn is one of taking 3 different gems, taking 2 of one color when 4 or more of it are left, reserving a card (at most
// 3, with a gold if any is left, face up or blind from the top of a deck) or buying a face-up or reserved card. Nobody may
// hold more than 10 tokens. A noble visits at the end of the turn, one per turn. Once someone reaches 15 points the round
// is played to its end; ties go to fewer cards, then more nobles, then more tokens left, then the later seat.
// The wiki does not say whether fewer than 3 gems may be taken; like most published tables, a player may take every color
// that is left when fewer than 3 colors are left.
export const stepTime = 60_000;
export const winPoints = 15;
export const tokenLimit = 10;
export const reserveLimit = 3;
export const goldCount = 5;
export const nobleCount = count => count + 1;
export const gemCount = count => count <= 2 ? 4 : count === 3 ? 5 : 7;

// Colors 0~4 are the gems, 5 is gold. The order is the one the cards print their costs in.
export const colors = ['white', 'blue', 'green', 'red', 'black'];
export const GOLD = 5;
export const tokenColors = [...colors, 'gold'];
export const colorNames = ['다이아몬드', '사파이어', '에메랄드', '루비', '오닉스', '황금'];
export const levels = [1, 2, 3];

// The 90 development cards as [level, bonus color, points, [white, blue, green, red, black] cost]. Every color has the same
// set of cost shapes in each level, as in the box.
const cardRows = [
  [1, 4, 0, [1, 1, 1, 1, 0]], [1, 4, 0, [1, 2, 1, 1, 0]], [1, 4, 0, [2, 2, 0, 1, 0]], [1, 4, 0, [0, 0, 1, 3, 1]], [1, 4, 0, [0, 0, 2, 1, 0]], [1, 4, 0, [2, 0, 2, 0, 0]], [1, 4, 0, [0, 0, 3, 0, 0]], [1, 4, 1, [0, 4, 0, 0, 0]],
  [1, 1, 0, [1, 0, 1, 1, 1]], [1, 1, 0, [1, 0, 1, 2, 1]], [1, 1, 0, [1, 0, 2, 2, 0]], [1, 1, 0, [0, 1, 3, 1, 0]], [1, 1, 0, [1, 0, 0, 0, 2]], [1, 1, 0, [0, 0, 2, 0, 2]], [1, 1, 0, [0, 0, 0, 0, 3]], [1, 1, 1, [0, 0, 0, 4, 0]],
  [1, 0, 0, [0, 1, 1, 1, 1]], [1, 0, 0, [0, 1, 2, 1, 1]], [1, 0, 0, [0, 2, 2, 0, 1]], [1, 0, 0, [3, 1, 0, 0, 1]], [1, 0, 0, [0, 0, 0, 2, 1]], [1, 0, 0, [0, 2, 0, 0, 2]], [1, 0, 0, [0, 3, 0, 0, 0]], [1, 0, 1, [0, 0, 4, 0, 0]],
  [1, 2, 0, [1, 1, 0, 1, 1]], [1, 2, 0, [1, 1, 0, 1, 2]], [1, 2, 0, [0, 1, 0, 2, 2]], [1, 2, 0, [1, 3, 1, 0, 0]], [1, 2, 0, [2, 1, 0, 0, 0]], [1, 2, 0, [0, 2, 0, 2, 0]], [1, 2, 0, [0, 0, 0, 3, 0]], [1, 2, 1, [0, 0, 0, 0, 4]],
  [1, 3, 0, [1, 1, 1, 0, 1]], [1, 3, 0, [2, 1, 1, 0, 1]], [1, 3, 0, [2, 0, 1, 0, 2]], [1, 3, 0, [1, 0, 0, 1, 3]], [1, 3, 0, [0, 2, 1, 0, 0]], [1, 3, 0, [2, 0, 0, 2, 0]], [1, 3, 0, [3, 0, 0, 0, 0]], [1, 3, 1, [4, 0, 0, 0, 0]],
  [2, 4, 1, [3, 2, 2, 0, 0]], [2, 4, 1, [3, 0, 3, 0, 2]], [2, 4, 2, [0, 1, 4, 2, 0]], [2, 4, 2, [0, 0, 5, 3, 0]], [2, 4, 2, [5, 0, 0, 0, 0]], [2, 4, 3, [0, 0, 0, 0, 6]],
  [2, 1, 1, [0, 2, 2, 3, 0]], [2, 1, 1, [0, 2, 3, 0, 3]], [2, 1, 2, [5, 3, 0, 0, 0]], [2, 1, 2, [2, 0, 0, 1, 4]], [2, 1, 2, [0, 5, 0, 0, 0]], [2, 1, 3, [0, 6, 0, 0, 0]],
  [2, 0, 1, [0, 0, 3, 2, 2]], [2, 0, 1, [2, 3, 0, 3, 0]], [2, 0, 2, [0, 0, 1, 4, 2]], [2, 0, 2, [0, 0, 0, 5, 3]], [2, 0, 2, [0, 0, 0, 5, 0]], [2, 0, 3, [6, 0, 0, 0, 0]],
  [2, 2, 1, [3, 0, 2, 3, 0]], [2, 2, 1, [2, 3, 0, 0, 2]], [2, 2, 2, [4, 2, 0, 0, 1]], [2, 2, 2, [0, 5, 3, 0, 0]], [2, 2, 2, [0, 0, 5, 0, 0]], [2, 2, 3, [0, 0, 6, 0, 0]],
  [2, 3, 1, [2, 0, 0, 2, 3]], [2, 3, 1, [0, 3, 0, 2, 3]], [2, 3, 2, [1, 4, 2, 0, 0]], [2, 3, 2, [3, 0, 0, 0, 5]], [2, 3, 2, [0, 0, 0, 0, 5]], [2, 3, 3, [0, 0, 0, 6, 0]],
  [3, 4, 3, [3, 3, 5, 3, 0]], [3, 4, 4, [0, 0, 0, 7, 0]], [3, 4, 4, [0, 0, 3, 6, 3]], [3, 4, 5, [0, 0, 0, 7, 3]],
  [3, 1, 3, [3, 0, 3, 3, 5]], [3, 1, 4, [7, 0, 0, 0, 0]], [3, 1, 4, [6, 3, 0, 0, 3]], [3, 1, 5, [7, 3, 0, 0, 0]],
  [3, 0, 3, [0, 3, 3, 5, 3]], [3, 0, 4, [0, 0, 0, 0, 7]], [3, 0, 4, [3, 0, 0, 3, 6]], [3, 0, 5, [3, 0, 0, 0, 7]],
  [3, 2, 3, [5, 3, 0, 3, 3]], [3, 2, 4, [0, 7, 0, 0, 0]], [3, 2, 4, [3, 6, 3, 0, 0]], [3, 2, 5, [0, 7, 3, 0, 0]],
  [3, 3, 3, [3, 5, 3, 0, 3]], [3, 3, 4, [0, 0, 7, 0, 0]], [3, 3, 4, [0, 3, 6, 3, 0]], [3, 3, 5, [0, 0, 7, 3, 0]],
];
export const cards = cardRows.map(([level, color, points, cost], id) => ({ id, level, color, points, cost }));

// The 10 nobles, 3 points each, as the bonuses they ask for: two neighbouring colors 4 each, or three in a row 3 each.
export const noblePoints = 3;
export const nobles = [
  [0, 0, 4, 4, 0], [3, 0, 0, 3, 3], [4, 0, 0, 0, 4], [0, 4, 4, 0, 0], [0, 3, 3, 3, 0],
  [3, 3, 3, 0, 0], [0, 0, 0, 4, 4], [3, 3, 0, 0, 3], [0, 0, 3, 3, 3], [4, 4, 0, 0, 0],
];

export const sum = values => values.reduce((total, value) => total + value, 0);
export const tokenTotal = player => sum(player.tokens);

export function bonuses(player) {
  const counts = [0, 0, 0, 0, 0];
  for (const id of player.cards ?? []) counts[cards[id].color]++;
  return counts;
}

export const points = player => sum((player.cards ?? []).map(id => cards[id].points)) + (player.nobles?.length ?? 0) * noblePoints;
export const nobleReady = (player, id, owned = bonuses(player)) => nobles[id].every((need, color) => owned[color] >= need);

// What buying a card takes from a player: bonuses first, then gems of that color, then gold for the rest. Null if short.
export function payment(player, id) {
  const owned = bonuses(player);
  const pay = [0, 0, 0, 0, 0, 0];
  cards[id].cost.forEach((cost, color) => {
    const due = Math.max(0, cost - owned[color]);
    pay[color] = Math.min(due, player.tokens[color]);
    pay[GOLD] += due - pay[color];
  });
  return pay[GOLD] <= player.tokens[GOLD] ? pay : null;
}

// Nothing at all to do: no gem left to take, nothing to reserve or no room to, and nothing affordable. Only then may a
// player pass. deckCount is how many cards are left in each level's deck.
export function stuck(table, deckCount, player) {
  const faceUp = table.market.flat().filter(id => id != null);
  const canTake = table.bank.slice(0, GOLD).some(Boolean);
  const canReserve = player.reserved.length < reserveLimit && (faceUp.length > 0 || deckCount.some(Boolean));
  const canBuy = [...faceUp, ...player.reserved.map(entry => entry.card).filter(id => id != null)].some(id => payment(player, id));
  return !canTake && !canReserve && !canBuy;
}

// Why a choice of gems may not be taken, or null when it may: 3 different, 2 of one color with 4 or more left,
// or every color left when fewer than 3 are.
export function takeProblem(bank, gems) {
  if (!Array.isArray(gems) || !gems.length || gems.length > 3 || !gems.every(color => Number.isInteger(color) && color >= 0 && color < GOLD)) {
    return '가져올 보석을 골라 주세요.';
  }
  if (gems.some(color => !bank[color])) return '남은 보석만 가져올 수 있습니다.';
  if (gems.length === 2 && gems[0] === gems[1]) return bank[gems[0]] >= 4 ? null : '같은 색 2개는 그 보석이 4개 이상 남았을 때만 가져올 수 있습니다.';
  if (new Set(gems).size !== gems.length) return '같은 색 2개를 가져오거나 서로 다른 색을 골라 주세요.';
  const left = colors.filter((_, color) => bank[color] > 0).length;
  if (gems.length < 3 && gems.length < left) return '서로 다른 색 3개를 골라 주세요. 남은 색이 3가지보다 적을 때만 적게 가져올 수 있습니다.';
  return null;
}

// Tapping a gem in the bank: a second tap on a lone pick asks for two of it (when 4 or more are left), taps on a picked
// color drop it, and a third different color is the most one can add.
export function toggleGem(bank, gems, color) {
  const double = gems.length === 2 && gems[0] === gems[1];
  if (double) return gems[0] === color ? [] : [color];
  if (gems.includes(color)) return gems.length === 1 && bank[color] >= 4 ? [color, color] : gems.filter(gem => gem !== color);
  return gems.length < 3 ? [...gems, color] : gems;
}

export const cardLabel = id => {
  const card = cards[id];
  return `${card.level}단계 ${colorNames[card.color]} 카드${card.points ? ` ${card.points}점` : ''}`;
};
export const costLabel = cost => cost.map((count, color) => count ? `${colorNames[color]} ${count}` : '').filter(Boolean).join(' · ');
