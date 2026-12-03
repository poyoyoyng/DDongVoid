-- 미니카 레이싱 랩 기록 옆에 어떤 차로 달렸는지 함께 저장한다.
ALTER TABLE solo_runs ADD COLUMN detail TEXT;
ALTER TABLE solo_bests ADD COLUMN detail TEXT;
