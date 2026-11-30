// 스플렌더 그림: 원작(Space Cowboys, 그림 Pascal Quidault)의 느낌을 따라 이 사이트에서 새로 그린 SVG입니다.
// 보석은 면이 보이도록 바깥·안쪽 윤곽을 잇는 조각으로 그리고, 왼쪽 위에서 빛이 오는 것처럼 조각마다 밝기를 달리합니다.

// [가장 밝음, 밝음, 어두움, 가장 어두움, 테이블(윗면)] 순서입니다.
const shades = {
  white: ['#ffffff', '#e4edf6', '#b8c8da', '#8a9fb6', '#f4f8fc'],
  blue: ['#a9d0ff', '#4b8ae6', '#2156b0', '#123170', '#6fa6f2'],
  green: ['#a8f3c2', '#36bd73', '#188444', '#0b4d26', '#5fd492'],
  red: ['#ffb0b0', '#ec4053', '#b51d31', '#6c0c1a', '#f7707e'],
  black: ['#9b8b7f', '#55463e', '#2e231e', '#140d0b', '#6e5d52'],
  gold: ['#fff6b8', '#ffd545', '#e1a516', '#94650a', '#ffe680'],
};

const point = ([x, y]) => `${x.toFixed(1)},${y.toFixed(1)}`;
const polygon = (points, fill) => `<polygon points="${points.map(point).join(' ')}" fill="${fill}"/>`;

// A face lit from the upper left is brightest; the shade follows the angle of its outward side.
function shadeOf(colors, a, b, center) {
  const nx = (a[0] + b[0]) / 2 - center[0];
  const ny = (a[1] + b[1]) / 2 - center[1];
  const light = (-nx - ny) / Math.hypot(nx, ny);
  return colors[light > 0.75 ? 0 : light > -0.1 ? 1 : light > -0.75 ? 2 : 3];
}

// A cut stone seen from above: rings of facets between the outline and a smaller table in the middle.
function cutStone(outline, colors, table = 0.55) {
  const center = outline.reduce(([sx, sy], [x, y]) => [sx + x / outline.length, sy + y / outline.length], [0, 0]);
  const inner = outline.map(([x, y]) => [center[0] + (x - center[0]) * table, center[1] + (y - center[1]) * table]);
  const faces = outline.map((a, index) => {
    const next = (index + 1) % outline.length;
    return polygon([a, outline[next], inner[next], inner[index]], shadeOf(colors, a, outline[next], center));
  });
  const glint = inner.slice(0, Math.ceil(inner.length / 3));
  return faces.join('') + polygon(inner, colors[4]) + polygon([center, ...glint], colors[0] + 'aa');
}

const ring = (count, rx, ry, turn = 0) => Array.from({ length: count }, (_, index) => {
  const angle = turn + (index / count) * Math.PI * 2;
  return [20 + Math.cos(angle) * rx, 20 + Math.sin(angle) * ry];
});

// 다이아몬드만 옆에서 본 모양(크라운과 파빌리온)으로 그려 한눈에 구별되게 합니다.
function diamond(colors) {
  const [l, t1, t2, r, b] = [[3, 15], [11, 6], [29, 6], [37, 15], [20, 36]];
  const [m1, m2] = [[15, 15], [25, 15]];
  return polygon([l, t1, m1], colors[1]) + polygon([t1, t2, m2, m1], colors[0]) + polygon([t2, r, m2], colors[2])
    + polygon([l, m1, b], colors[1]) + polygon([m1, m2, b], colors[4]) + polygon([m2, r, b], colors[3])
    + `<path d="M11 6 15 15M29 6 25 15M3 15H37" stroke="${colors[3]}" stroke-width=".6" fill="none" opacity=".55"/>`;
}

// 황금은 금괴로 그립니다.
function goldBar(colors) {
  return polygon([[4, 31], [36, 31], [31, 18], [9, 18]], colors[2]) + polygon([[9, 18], [31, 18], [27, 10], [13, 10]], colors[0])
    + polygon([[31, 18], [36, 31], [33, 31], [29, 19]], colors[3]) + polygon([[13, 10], [27, 10], [25, 13], [15, 13]], '#ffffffaa')
    + `<path d="M9 18H31" stroke="${colors[3]}" stroke-width=".7"/>`;
}

const stones = {
  white: diamond,
  blue: colors => cutStone(ring(10, 14, 17, -Math.PI / 2), colors, 0.5),
  green: colors => cutStone([[12, 3], [28, 3], [35, 10], [35, 30], [28, 37], [12, 37], [5, 30], [5, 10]], colors, 0.6),
  red: colors => cutStone(ring(6, 17, 17, Math.PI / 6), colors, 0.5),
  black: colors => cutStone([[20, 3], [35, 13], [31, 34], [9, 35], [4, 14]], colors, 0.52),
  gold: goldBar,
};

export const gemNames = { white: '다이아몬드', blue: '사파이어', green: '에메랄드', red: '루비', black: '오닉스', gold: '황금' };

// One gem, sized by CSS. The name is spoken once by the surrounding control, so the picture itself stays silent.
export function gemSvg(color, classes = '') {
  return `<svg class="sp-gem ${classes}" viewBox="0 0 40 40" aria-hidden="true" focusable="false">${stones[color](shades[color])}</svg>`;
}

// 토큰은 원작처럼 가장자리에 흰 무늬가 있는 칩 위에 보석을 올립니다.
const chipColors = { white: ['#f2eee4', '#cfc7b4'], blue: ['#2b5fb6', '#1b3f80'], green: ['#1f8b4e', '#135b32'], red: ['#c72c3e', '#861827'], black: ['#3a302b', '#1c1613'], gold: ['#e9b824', '#a87b0c'] };

export function chipSvg(color) {
  const [face, rim] = chipColors[color];
  const edge = color === 'white' ? '#a99d84' : '#ffffffcc';
  return `<svg class="sp-chip-art" viewBox="0 0 48 48" aria-hidden="true" focusable="false">
    <circle cx="24" cy="24" r="23" fill="${rim}"/>
    <circle cx="24" cy="24" r="20.5" fill="none" stroke="${edge}" stroke-width="5" stroke-dasharray="6.4 9.7"/>
    <circle cx="24" cy="24" r="16" fill="${face}" stroke="${rim}" stroke-width="1.5"/>
    <g transform="translate(10 10) scale(.7)">${stones[color](shades[color])}</g></svg>`;
}

// 카드 배경: 1단계는 광산, 2단계는 보석을 나르는 배·수레, 3단계는 보석상이 있는 도시 풍경입니다.
const scenes = {
  1: '<path d="M0 70 22 38 34 52 52 24 74 60 100 34V100H0Z" opacity=".55"/><path d="M0 84 30 66 60 80 100 62V100H0Z"/><rect x="46" y="72" width="16" height="9" rx="1.5" opacity=".9"/><circle cx="49" cy="83" r="2.6"/><circle cx="59" cy="83" r="2.6"/><path d="M14 76 18 58h6l4 18" opacity=".8"/>',
  2: '<path d="M0 78C20 72 40 84 60 78S90 72 100 76V100H0Z"/><path d="M28 72h42l-7 9H35Z" opacity=".95"/><path d="M48 70V36l17 30Z" opacity=".75"/><path d="M46 70V42L33 66Z" opacity=".6"/><path d="M0 58 18 50 40 56 64 46 100 54V60H0Z" opacity=".35"/>',
  3: '<path d="M0 100V58h14V44l7-8 7 8v14h10V50h18V40l9-12 9 12v10h12V62h14v38Z" opacity=".6"/><path d="M0 100V74h22V64h16v10h22V60l10-8 10 8v14h20v26Z"/><path d="M28 74v-6a4 4 0 0 1 8 0v6M64 74v-8a5 5 0 0 1 10 0v8" fill="#fff" opacity=".25"/>',
};
const cardTint = { white: ['#e9e4d8', '#b8ac95'], blue: ['#9cc0e8', '#3d6ea8'], green: ['#a9d8b0', '#3f7c4c'], red: ['#eaa79f', '#a0473f'], black: ['#b7a99c', '#5b4b40'] };

export function cardScene(level, color) {
  const [sky, land] = cardTint[color];
  return `<svg class="sp-scene" viewBox="0 0 100 100" preserveAspectRatio="xMidYMid slice" aria-hidden="true" focusable="false">
    <rect width="100" height="100" fill="${sky}"/><g fill="${land}">${scenes[level]}</g></svg>`;
}

// 귀족 초상: 르네상스풍 모자와 주름 칼라를 두른 인물을 귀족마다 다른 옷 색으로 그립니다.
const robes = ['#7b2d3b', '#2f4f7f', '#3d6b45', '#6b4a2b', '#5a3a72', '#8a6420', '#2d5c63', '#7a3a1e', '#43405f', '#6d2f55'];
export function nobleSvg(id) {
  const robe = robes[id % robes.length];
  const hat = id % 3 === 0 ? `<path d="M30 30c4-14 36-14 40 0Z" fill="${robe}"/><ellipse cx="50" cy="30" rx="24" ry="5" fill="#1d1713"/>`
    : id % 3 === 1 ? '<path d="M33 31c2-12 32-12 34 0l-4 2H37Z" fill="#1d1713"/><circle cx="64" cy="25" r="4" fill="#e9d6a1"/>'
      : `<path d="M34 33c0-14 32-14 32 0" fill="#5a3b25"/><path d="M38 22h24l-3-8-5 5-4-7-4 7-5-5Z" fill="#e0b13a"/>`;
  return `<svg class="sp-portrait" viewBox="0 0 100 100" aria-hidden="true" focusable="false">
    <rect width="100" height="100" fill="#d9c49b"/><circle cx="50" cy="44" r="34" fill="#efe0bd" opacity=".55"/>
    <path d="M14 100c2-22 16-32 36-32s34 10 36 32Z" fill="${robe}"/>
    <path d="M28 70c6 6 38 6 44 0l-4 9c-8 5-28 5-36 0Z" fill="#f7f1e3" stroke="#cfc2a3"/>
    <ellipse cx="50" cy="46" rx="14" ry="17" fill="#e7bf98"/>
    <path d="M37 50c2 14 24 14 26 0-4 6-22 6-26 0Z" fill="#5a3b25" opacity="${id % 2 ? '.85' : '0'}"/>
    ${hat}</svg>`;
}
