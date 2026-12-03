import { cars } from './minicar-model.js';

// Each car is drawn from the same shapes on the race canvas and in the car pictures, seen from above with
// the nose at +x and y across the car, in race pixels. Fills name the car's own colours or fixed ones.
//   ['rect', x, y, width, height, radius, fill, outline?]   ['poly', [[x, y], …], fill, outline?]
//   ['circle', x, y, radius, fill]   ['flame', [[x, y], …]] — a booster flame, shown while the car is moving.
const DARK = '#262b3d', GLASS = '#cfefff', LIGHT = '#ffffff', LAMP = '#fff3a6';

export const carShapes = {
  // 밸런스: a round little hatchback.
  toto: {
    shadow: [-14, -6, 30, 18],
    parts: [
      ['rect', -11, -10, 7, 4, 1.5, DARK], ['rect', 4, -10, 7, 4, 1.5, DARK], ['rect', -11, 6, 7, 4, 1.5, DARK], ['rect', 4, 6, 7, 4, 1.5, DARK],
      ['rect', -14, -8, 28, 16, 7, 'body', true],
      ['rect', -7, -6, 10, 12, 4, 'trim'],
      ['rect', 3, -5.5, 4.5, 11, 2, GLASS],
      ['rect', -10.5, -4.5, 3, 9, 1.5, GLASS],
      ['circle', 12.5, -4.5, 1.6, LAMP], ['circle', 12.5, 4.5, 1.6, LAMP],
    ],
  },
  // 스피드: a long, low racer with a pointed nose, wings at both ends and a white stripe.
  bullet: {
    shadow: [-18, -6, 38, 16],
    parts: [
      ['rect', -15, -9.5, 8, 4, 1.5, DARK], ['rect', 5, -8.5, 7, 3.5, 1.5, DARK], ['rect', -15, 5.5, 8, 4, 1.5, DARK], ['rect', 5, 5, 7, 3.5, 1.5, DARK],
      ['poly', [[19, 0], [12, -3.5], [2, -6], [-13, -6], [-16, -4], [-16, 4], [-13, 6], [2, 6], [12, 3.5]], 'body', true],
      ['rect', -16, -1.3, 33, 2.6, 1, LIGHT],
      ['rect', -5, -3, 8, 6, 3, DARK],
      ['rect', -3.5, -2, 4, 4, 2, GLASS],
      ['rect', 12, -7.5, 2.5, 15, 1, 'trim'],
      ['rect', -20, -8.5, 3.5, 17, 1, 'trim'],
    ],
  },
  // 코너링: a flat, wide kart on big tyres that stick out, with the driver's helmet in the middle.
  gripper: {
    shadow: [-13, -9, 28, 22],
    parts: [
      ['rect', -13, -12, 9, 5.5, 2, DARK], ['rect', 4, -12, 9, 5.5, 2, DARK], ['rect', -13, 6.5, 9, 5.5, 2, DARK], ['rect', 4, 6.5, 9, 5.5, 2, DARK],
      ['rect', -11, -8, 22, 16, 6, 'body', true],
      ['rect', 10, -9.5, 3, 19, 1.5, 'trim'],
      ['rect', -14, -7.5, 2.5, 15, 1, DARK],
      ['circle', -2, 0, 4.8, 'trim'],
      ['rect', 0.5, -2.8, 2.6, 5.6, 1.3, GLASS],
    ],
  },
  // 탱크: a big, boxy machine on caterpillar tracks with a dozer blade at the front.
  dozer: {
    shadow: [-15, -10, 36, 24],
    parts: [
      ['rect', -16, -12, 30, 5.5, 2.5, DARK], ['rect', -16, 6.5, 30, 5.5, 2.5, DARK],
      ['rect', -13, -11, 2, 3.5, .5, '#4a5068'], ['rect', -7, -11, 2, 3.5, .5, '#4a5068'], ['rect', -1, -11, 2, 3.5, .5, '#4a5068'], ['rect', 5, -11, 2, 3.5, .5, '#4a5068'],
      ['rect', -13, 7.5, 2, 3.5, .5, '#4a5068'], ['rect', -7, 7.5, 2, 3.5, .5, '#4a5068'], ['rect', -1, 7.5, 2, 3.5, .5, '#4a5068'], ['rect', 5, 7.5, 2, 3.5, .5, '#4a5068'],
      ['rect', -15, -8, 28, 16, 3, 'body', true],
      ['rect', -8, -6, 11, 12, 2, 'trim'],
      ['rect', 1.5, -5, 3, 10, 1, GLASS],
      ['poly', [[14, -11], [19, -12.5], [19, 12.5], [14, 11]], 'trim', true],
      ['circle', -12.5, -5.5, 1, '#ffffffaa'], ['circle', -12.5, 5.5, 1, '#ffffffaa'], ['circle', 10.5, -5.5, 1, '#ffffffaa'], ['circle', 10.5, 5.5, 1, '#ffffffaa'],
    ],
  },
  // 로켓: a capsule with a nose cone, tail fins and twin boosters that blaze while it drives.
  spark: {
    shadow: [-16, -7, 36, 18],
    parts: [
      ['flame', [[-16, -4], [-25, -2.5], [-21, 0], [-25, 2.5], [-16, 4]]],
      ['rect', -10, -9, 6, 3.5, 1.5, DARK], ['rect', 4, -9, 6, 3.5, 1.5, DARK], ['rect', -10, 5.5, 6, 3.5, 1.5, DARK], ['rect', 4, 5.5, 6, 3.5, 1.5, DARK],
      ['poly', [[-10, -6], [-17, -11], [-6, -6]], 'trim', true], ['poly', [[-10, 6], [-17, 11], [-6, 6]], 'trim', true],
      ['rect', -13, -6, 27, 12, 6, 'body', true],
      ['poly', [[13, -5], [20, 0], [13, 5]], 'trim', true],
      ['rect', -17, -4.5, 5, 3.5, 1, DARK], ['rect', -17, 1, 5, 3.5, 1, DARK],
      ['rect', 1, -3, 7, 6, 3, GLASS],
      ['circle', -5, 0, 2.2, LIGHT],
    ],
  },
};

const fillOf = (fill, car) => fill === 'body' ? car.color : fill === 'trim' ? car.trim : fill;

// The picture beside a car's name: nose up, its shadow under it.
export function carArt(index, size = 46) {
  const car = cars[index];
  const { shadow, parts } = carShapes[car.id];
  const outline = `stroke="${car.trim}" stroke-width=".9"`;
  const shapes = parts.map(part => {
    const [kind] = part;
    if (kind === 'rect') {
      const [, x, y, w, h, r, fill, edge] = part;
      return `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fillOf(fill, car)}"${edge ? ' ' + outline : ''}/>`;
    }
    if (kind === 'circle') return `<circle cx="${part[1]}" cy="${part[2]}" r="${part[3]}" fill="${fillOf(part[4], car)}"/>`;
    const points = part[1].map(([x, y]) => x + ',' + y).join(' ');
    if (kind === 'flame') return `<polygon points="${points}" fill="#ff9a3c"/><polygon points="${part[1].map(([x, y]) => (-16 + (x + 16) * .55) + ',' + y * .55).join(' ')}" fill="#ffe066"/>`;
    return `<polygon points="${points}" fill="${fillOf(part[2], car)}"${part[3] ? ' ' + outline : ''} stroke-linejoin="round"/>`;
  }).join('');
  return `<svg class="mc-car-art" viewBox="0 0 60 100" width="${size * .6}" height="${size}" aria-hidden="true">
    <g transform="translate(30 50) rotate(-90) scale(2.45)">
      <rect x="${shadow[0] - 1}" y="${shadow[1] + 2}" width="${shadow[2]}" height="${shadow[3]}" rx="6" fill="#1f2b5c22"/>${shapes}
    </g></svg>`;
}

// The same car on the race canvas; the context is already at the car's place and heading.
export function paintCarBody(ctx, index, { moving = false, time = 0 } = {}) {
  const car = cars[index];
  const { shadow, parts } = carShapes[car.id];
  ctx.fillStyle = '#1f2b5c33';
  ctx.beginPath(); ctx.roundRect(shadow[0] + 1, shadow[1] + 2, shadow[2], shadow[3], 6); ctx.fill();
  ctx.lineJoin = 'round';
  ctx.lineWidth = 1.4;
  ctx.strokeStyle = car.trim;
  for (const part of parts) {
    const [kind] = part;
    if (kind === 'flame') {
      if (!moving) continue;
      const flicker = 1 + Math.sin(time / 40) * .18;
      ctx.fillStyle = '#ff9a3c';
      ctx.beginPath();
      part[1].forEach(([x, y], at) => at ? ctx.lineTo(-16 + (x + 16) * flicker, y) : ctx.moveTo(x, y));
      ctx.closePath(); ctx.fill();
      ctx.fillStyle = '#ffe066';
      ctx.beginPath();
      part[1].forEach(([x, y], at) => at ? ctx.lineTo(-16 + (x + 16) * flicker * .55, y * .55) : ctx.moveTo(x, y * .55));
      ctx.closePath(); ctx.fill();
      continue;
    }
    ctx.beginPath();
    if (kind === 'rect') {
      const [, x, y, w, h, r, fill, edge] = part;
      ctx.roundRect(x, y, w, h, r);
      ctx.fillStyle = fillOf(fill, car);
      ctx.fill();
      if (edge) ctx.stroke();
    } else if (kind === 'circle') {
      ctx.arc(part[1], part[2], part[3], 0, Math.PI * 2);
      ctx.fillStyle = fillOf(part[4], car);
      ctx.fill();
    } else {
      part[1].forEach(([x, y], at) => at ? ctx.lineTo(x, y) : ctx.moveTo(x, y));
      ctx.closePath();
      ctx.fillStyle = fillOf(part[2], car);
      ctx.fill();
      if (part[3]) ctx.stroke();
    }
  }
}
