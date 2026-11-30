// Draws as many sticks as the thrower holds (등가교환 3 · 짐덩이와 복덩이 5 · 과유불급 6).
// Flat faces match the movement result, 과유불급's 꽝 lands every stick flat, and the marked flat stick represents 빽도.
export function throwFaces(value,sticks=4){
  const flat=value===-1?1:value===5?0:value===0?sticks:Math.min(value,sticks);
  return Array.from({length:sticks},(_,i)=>`${i<flat?'flat':'round'}${value===-1&&i===0?' marked':''}`);
}
