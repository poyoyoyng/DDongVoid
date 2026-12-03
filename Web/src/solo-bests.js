// Boards where the smaller number is the better record.
export const fastestFirst = game => game === 'reaction' || game.startsWith('minicar-');

// A finished run becomes the account's best when it beats the old one, and the car it was driven with goes along.
export const saveBest = (db, runId, game) => db.prepare(`
  INSERT INTO solo_bests (game, account_id, score, detail)
  SELECT game, account_id, finished_score, detail FROM solo_runs WHERE id = ?1
  ON CONFLICT(game, account_id) DO UPDATE SET
    score = CASE WHEN ?2 THEN MIN(solo_bests.score, excluded.score) ELSE MAX(solo_bests.score, excluded.score) END,
    detail = CASE WHEN (?2 AND excluded.score < solo_bests.score) OR (NOT ?2 AND excluded.score > solo_bests.score)
      THEN excluded.detail ELSE solo_bests.detail END
`).bind(runId, fastestFirst(game) ? 1 : 0);
