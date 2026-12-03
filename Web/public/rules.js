export const games = {
  dodge: { title: '똥 피하기', description: '떨어지는 똥을 피해서 오래 살아남으세요.', mode: '싱글', max: 1 },
  rhythm: { title: '키보드 리듬', description: '내려오는 블록이 판정선에 닿을 때 S D K L 키를 누르세요.', mode: '싱글', max: 1 },
  sides: { title: '니편내편', description: '줄 선 캐릭터를 같은 편이 있는 쪽으로 재빨리 보내세요.', mode: '싱글', max: 1 },
  reaction: { title: '반응속도 테스트', description: '빨강에서 초록으로 바뀌면 터치! 나의 반응속도는 몇 ms일까요?', mode: '싱글', max: 1 },
  minicar: { title: '비켜슈발', description: '방향키로 미니카를 몰아 트랙별 랩타임 랭킹에 도전하세요. 혼자 타임어택도, 최대 8명 레이스도!', mode: '싱글 · 1~8인 레이스', min: 1, max: 8, solo: true },
  slap: { title: '맞짱', description: '공격, 방어, 기 모으기로 상대의 체력을 깎으세요.', mode: '2인 대전', max: 2 },
  ciao: { title: '차오차오', description: '주사위 눈을 속이고 상대의 선언을 의심하세요.', mode: '2~4인 대전', max: 4 },
  onecard: { title: '원카드', description: '특수 카드를 활용해 손패를 먼저 모두 내세요.', mode: '2~4인 대전', max: 4 },
  yacht: { title: '야추', description: '주사위 다섯 개로 열두 칸의 점수판을 채우세요.', mode: '2인 대전', max: 2 },
  omok: { title: '오목', description: '렌주룰로 다섯 개를 먼저 한 줄로 이으세요.', mode: '2인 대전', max: 2 },
  seotda: { title: '섯다', description: '화투 두 장으로 족보를 겨루고 판돈을 따세요.', mode: '2~4인 대전', max: 4 },
  saboteur: { title: '사보타지', description: '광부는 금을 향해 굴을 파고, 숨은 방해꾼은 몰래 길을 막으세요.', mode: '3~10인 대전', max: 10, min: 3 },
  davinci: { title: '다빈치 코드', description: '숨겨진 숫자 패를 추리해 상대의 코드를 모두 밝혀내세요.', mode: '2~4인 대전', max: 4 },
  bluemarble: { title: '부루마불', description: '세계 도시를 사고 건물을 지어 통행료를 받으세요.', mode: '2~4인 대전', max: 4 },
  splendor: { title: '스플렌더', description: '보석을 모아 개발 카드를 사고 귀족을 맞이해 15점을 먼저 넘기세요.', mode: '2~4인 대전', max: 4 },
  jeungyut: { title: '증윷', description: '세 번의 증강 선택과 알까기! 나만의 전략으로 말 4개를 완주하세요.', mode: '2~4인 개인전', min: 2, max: 4 },
};

// Single-player games, and games that also have a single-player mode (solo), open on their own page.
export const playPath = id => games[id].max === 1 || games[id].solo ? 'play' : 'lobby';

// The account with this nickname can delete any room from the lobby.
export const isAdmin = account => account?.name === '포요용';

// A 섯다 seat left mid-hand has folded and a car left mid-race is out, so nobody can take them over until the end.
export const canTakeSeat = room => room.status === 'playing'
  ? room.game !== 'seotda' && room.game !== 'minicar' && room.players.some(player => player.vacant)
  : room.status !== 'deleted' && room.players.length < games[room.game].max;

export const suits = ['♠', '♥', '♦', '♣'];
export const suitNames = ['스페이드', '하트', '다이아몬드', '클로버'];
export const zones = ['상단', '중단', '하단'];
export const powerNames = ['기본공격', '강한 뺨', '필살뺨'];
export const powerCosts = [0, 1, 3];

export const yachtCategories = [
  '1', '2', '3', '4', '5', '6', '찬스', '포 다이스',
  '풀 하우스', 'S. 스트레이트', 'L. 스트레이트', '야추',
];

export const sum = values => values.reduce((total, value) => total + (value ?? 0), 0);
export const yachtBonus = scores => sum(scores.slice(0, 6)) >= 63 ? 35 : 0;
export const yachtTotal = scores => sum(scores) + yachtBonus(scores);
// The bonus fails once even five of every empty upper face cannot close the gap.
export function yachtBonusStatus(scores) {
  const upper = Array.from({ length: 6 }, (_, index) => scores[index]);
  const total = sum(upper);
  if (total >= 63) return '성공';
  const reach = total + upper.reduce((best, score, index) => best + (score == null ? 5 * (index + 1) : 0), 0);
  return reach < 63 ? '실패' : (63 - total) + '점 남음';
}

export function yachtScore(category, dice) {
  if (dice.length !== 5 || dice.some(die => die < 1 || die > 6)) return 0;
  const counts = Array.from({ length: 6 }, (_, index) => dice.filter(die => die === index + 1).length);
  const hasRun = length => counts.some((_, index) =>
    index + length <= counts.length && counts.slice(index, index + length).every(Boolean));
  if (category < 6) return counts[category] * (category + 1);
  switch (category) {
    case 6: return sum(dice);
    case 7: return Math.max(...counts) >= 4 ? sum(dice) : 0;
    case 8: return counts.includes(5) || (counts.includes(3) && counts.includes(2)) ? sum(dice) : 0;
    case 9: return hasRun(4) ? 15 : 0;
    case 10: return hasRun(5) ? 30 : 0;
    case 11: return counts.includes(5) ? 50 : 0;
    default: return 0;
  }
}

export const cardRank = card => card < 52 ? card % 13 + 1 : 0;
export const cardSuit = card => Math.floor(card / 13);

export function cardName(card) {
  if (card === 52) return '흑조커';
  if (card === 53) return '컬러 조커';
  const rank = cardRank(card);
  return suits[cardSuit(card)] + ' ' + ({ 1: 'A', 11: 'J', 12: 'Q', 13: 'K' }[rank] ?? rank);
}

export function cardAttack(card) {
  if (card === 53) return 7;
  if (card === 52 || card === 0) return 5;
  return { 1: 3, 2: 2 }[cardRank(card)] ?? 0;
}

export function legalCard(card, top, activeSuit, pendingAttack) {
  const rank = cardRank(card);
  const topRank = cardRank(top);
  if (!pendingAttack) return card >= 52 || activeSuit === null || cardSuit(card) === activeSuit || rank === topRank;
  if (top === 53) return false;
  if (top === 52) return card === 0 || card >= 52;
  if (top === 0) return card >= 52;
  if (card >= 52) return true;
  if (topRank === 2) return rank === 2 || (cardSuit(card) === activeSuit && [1, 3].includes(rank));
  return topRank === 1 && rank === 1;
}
