using System.Text.Json;
using DDongVoid.Core;

// The web engine's tests (Web/tests/jeungyut-engine.test.mjs), replayed against the C# port with the same draws.
internal static class JeungYutChecks
{
    public static void Run(string root, Action<string, Action> check, Action<bool, string> assert)
    {
        double Fixed() => .4;
        Func<double> Draw(double value) => () => value;
        void Reject(Action action)
        {
            try { action(); } catch (ArgumentException) { return; }
            throw new Exception("허용되지 않은 동작이 성공했습니다.");
        }
        JeungYutState Fresh() => JeungYut.Create(["청", "홍"], true, Fixed);
        void Put(JeungYutState s, int p, int id, params string[] path) => s.Players[p].Tokens[id].Path = [.. path];
        void Pending(JeungYutState s, int value) { s.Pending = [new() { Id = 1, Value = value }]; s.Throws = 0; s.Phase = JeungYut.Move; s.NextId = 2; }
        void Move(JeungYutState s, int id = 0, string route = "outer", Func<double>? rng = null) =>
            JeungYut.Act(s, new() { Type = "move", Token = id, Result = s.Pending[0].Id, Route = route }, rng ?? Fixed);
        void Roll(JeungYutState s, double draw) => JeungYut.Act(s, new() { Type = "roll" }, Draw(draw));
        void Pick(JeungYutState s, string id) { s.Phase = JeungYut.Augment; s.Offers = [id]; JeungYut.Act(s, new() { Type = "augment", Id = id }, Fixed); }
        string At(JeungYutState s, int p, int id) => JeungYut.Position(s.Players[p].Tokens[id]);
        JeungYutAction Flick(int token, double x, double y) => new() { Type = "flick", Token = token, PullX = x, PullY = y };
        string Json(JeungYutState s) => JsonSerializer.Serialize(s);

        check("증윷 29칸 말판과 16가지 윷 분포", () =>
        {
            assert(JeungYut.Nodes.Count == 29, "말판 칸 수 오류");
            var counts = new Dictionary<int, int>();
            for (var bits = 0; bits < 16; bits++)
            {
                var s = Fresh(); Put(s, 0, 0, "o5"); Roll(s, (bits + .1) / 16);
                var v = s.Pending[0].Value; counts[v] = counts.GetValueOrDefault(v) + 1;
            }
            assert(counts[1] == 3 && counts[2] == 6 && counts[3] == 4 && counts[4] == 1 && counts[5] == 1 && counts[-1] == 1, "윷 분포 오류");
        });
        check("증윷 출발·모서리·지름길·중앙·완주 경계", () =>
        {
            JeungYutToken T(params string[] path) => new() { Path = [.. path] };
            assert(JeungYut.Position(JeungYut.Walk(T(), 1)) == "o1", "출발 오류");
            assert(JeungYut.Position(JeungYut.Walk(T("o4"), 3, "shortcut")) == "o7", "모서리 통과는 바깥길");
            assert(JeungYut.Position(JeungYut.Walk(T("o5"), 3, "shortcut")) == "c" && JeungYut.Position(JeungYut.Walk(T("o5"), 4, "shortcut")) == "a4", "지름길 오류");
            assert(JeungYut.Position(JeungYut.Walk(T("o10"), 5, "shortcut")) == "b5", "왼쪽 위 지름길 오류");
            assert(JeungYut.Position(JeungYut.Walk(T("o19"), 1)) == "o0" && JeungYut.Position(JeungYut.Walk(T("o19"), 2)) == "finish", "완주 경계 오류");
            var center = T("o5", "a1", "a2", "c");
            assert(JeungYut.Position(JeungYut.Walk(center, 1, "short")) == "b4" && JeungYut.Position(JeungYut.Walk(center, 1, "long")) == "a4", "중앙 출구 오류");
            assert(JeungYut.Position(JeungYut.Walk(T("o1"), -1)) == "o0", "첫 칸 빽도는 출발·도착 칸");
            assert(JeungYut.Position(JeungYut.Walk(T("o0"), -1)) == "o19", "출발·도착 칸 빽도 오류");
        });
        check("증윷 첫 칸 빽도 뒤 다음 이동은 완주", () =>
        {
            var s = Fresh(); Put(s, 0, 0, "o1"); Pending(s, -1); Move(s); assert(At(s, 0, 0) == "o0", "첫 칸 빽도가 판을 벗어남");
            s.Active = 0; Pending(s, 1); Move(s); assert(s.Players[0].Tokens[0].Done, "출발·도착 칸에서 완주하지 않음");
        });
        check("증윷 빽도는 지나온 길로 · 대기 말은 빽도 불가 · 막힌 빽도는 턴 넘김", () =>
        {
            var s = Fresh(); Put(s, 0, 0, "o5", "a1", "a2", "c"); Pending(s, -1); Move(s); assert(At(s, 0, 0) == "a2", "빽도 경로 오류");
            var home = Fresh(); Pending(home, -1); assert(JeungYut.LegalMoves(home).Count == 0, "대기 말 빽도 허용");
            var pass = Fresh(); Roll(pass, 1.1 / 16); assert(pass.Active == 1 && pass.Players[1].Turn == 1, "쓸 수 없는 빽도가 턴을 넘기지 않음");
        });
        check("증윷 업기·잡기·추가 던지기", () =>
        {
            var s = Fresh(); Put(s, 0, 0, "o2"); Put(s, 0, 1, "o2"); Put(s, 1, 0, "o4"); Put(s, 1, 1, "o4"); Pending(s, 2); Move(s);
            assert(At(s, 0, 0) == "o4" && At(s, 0, 1) == "o4" && At(s, 1, 0) == "home" && At(s, 1, 1) == "home" && s.Throws == 1 && s.Active == 0, "업힌 말 잡기 오류");
            var acc = Fresh(); Roll(acc, 15.1 / 16); Roll(acc, 0); Roll(acc, 3.1 / 16);
            assert(acc.Pending.Select(r => r.Value).SequenceEqual([4, 5, 2]) && acc.Throws == 0 && acc.Active == 0, "윷·모 결과 모으기 오류");
            var yut = Fresh(); Put(yut, 1, 0, "o4"); Roll(yut, 15.1 / 16); Move(yut); assert(yut.Throws == 1, "윷으로 잡으면 추가 던지기 중복");
        });
        check("증윷 호신부·특수 승리·3·6·9턴 동시 증강 선택", () =>
        {
            var s = Fresh(); s.Players[1].Shields = 2; Put(s, 0, 0, "o2"); Put(s, 1, 0, "o4"); Pending(s, 2); Move(s);
            assert(At(s, 0, 0) == "o2" && At(s, 1, 0) == "o4" && s.Players[1].Shields == 1, "호신부 오류");
            var tower = Fresh(); for (var i = 0; i < 4; i++) Put(tower, 0, i, "c");
            JeungYut.CheckWin(tower, 0); assert(tower.Winner is null, "증강 없이 사단 합체 승리");
            tower.Players[0].Augments = ["tower"]; JeungYut.CheckWin(tower, 0); assert(tower.Winner == 0, "사단 합체 승리 오류");
            var line = Fresh(); for (var i = 0; i < 4; i++) Put(line, 0, i, "o" + (i + 1));
            line.Players[0].Augments = ["line"]; JeungYut.CheckWin(line, 0); assert(line.Winner == 0, "일렬횡대 승리 오류");
            var gap = Fresh(); gap.Players[0].Augments = ["line"]; foreach (var (n, i) in new[] { ("o1", 0), ("o2", 1), ("o4", 2), ("o5", 3) }) Put(gap, 0, i, n);
            JeungYut.CheckWin(gap, 0); assert(gap.Winner is null, "끊긴 일렬횡대를 승리로 판정");
            var d = Fresh(); var rounds = new List<int>(); var guard = 0;
            while (d.Players[d.First!.Value].Turn < 10 && d.Winner is null && guard++ < 300)
            {
                if (d.Phase == JeungYut.DraftPhase)
                {
                    rounds.Add(d.Players[d.First!.Value].Turn); assert(d.Active == d.First, "선 플레이어 차례에 증강 선택");
                    // The second player picks first: picks need not follow the turn order.
                    foreach (var i in new[] { 1, 0 })
                    {
                        var entry = d.Draft![i]!; assert(entry.Offers.Count == 3 && entry.Rerolls == 1, "증강 제안 3개 · 다시 제안받기 1번");
                        var old = entry.Offers.ToList(); JeungYut.Act(d, new() { Type = "draftReroll", Player = i }, Fixed);
                        assert(d.Draft[i]!.Offers.All(x => !old.Contains(x)), "다시 제안받기에 같은 증강");
                        Reject(() => JeungYut.Act(d, new() { Type = "draftReroll", Player = i }, Fixed)); Reject(() => JeungYut.Act(d, new() { Type = "roll" }, Fixed));
                        var id = d.Draft[i]!.Offers.FirstOrDefault(x => x is not ("choice" or "objection" or "chance")) ?? d.Draft[i]!.Offers[0];
                        JeungYut.Act(d, new() { Type = "augment", Id = id, Player = i }, Fixed);
                        if (i == 1 && d.Winner is null)
                        {
                            assert(d.Phase == JeungYut.DraftPhase, "모두 고를 때까지 증강 선택 유지");
                            Reject(() => JeungYut.Act(d, new() { Type = "augment", Id = id, Player = 1 }, Fixed));
                        }
                    }
                    if (d.Winner is not null) break;
                    assert(d.Phase != JeungYut.DraftPhase && d.Draft is null, "모두 고르면 이어서 진행");
                }
                foreach (var p in d.Players) foreach (var t in p.Tokens) { t.Path = []; t.Done = false; }
                if (d.Phase == JeungYut.FlickPhase) JeungYut.Act(d, new() { Type = "skipFlick" }, Fixed);
                if (d.Throws > 0) JeungYut.Act(d, new() { Type = "roll", Value = 1 }, Draw(1.1 / 16));
                else if (d.Pending.Count > 0) { var a = JeungYut.LegalMoves(d)[0]; JeungYut.Act(d, new() { Type = "move", Token = a.Token, Result = a.Result, Route = a.Route }, Fixed); }
            }
            assert(guard < 300 && d.Winner is null && rounds.SequenceEqual([3, 6, 9]) && d.Players.All(p => p.Drafts == 3), "선 플레이어의 3·6·9턴에 모두 동시에 증강 선택");
        });
        check("증윷 작지만 확실한·한 번 더 생각해·앞으로만·나 홀로·큰 걸음", () =>
        {
            var s = Fresh(); s.Players[0].Augments = ["choice"];
            Reject(() => JeungYut.Act(s, new() { Type = "roll", Value = 5 }, Fixed));
            JeungYut.Act(s, new() { Type = "roll", Value = 2 }, Draw(0)); assert(s.Pending[0].Value == 2, "도·개 선택 오류");
            var r = Fresh(); r.Players[0].Augments = ["reroll"]; Pending(r, 2); JeungYut.Act(r, new() { Type = "reroll", Result = 1 }, Draw(0));
            assert(r.Pending[0].Value == 5 && r.Throws == 1, "다시 던지기 오류"); Reject(() => JeungYut.Act(r, new() { Type = "reroll", Result = 1 }, Fixed));
            var f = Fresh(); f.Players[0].Augments = ["forward", "solo", "stride"]; f.Players[0].Turn = 3; Roll(f, 1.1 / 16);
            assert(f.Pending[0].Value == 1 && JeungYut.LegalMoves(f)[0].Steps == 3, "앞으로만·나 홀로·큰 걸음 거리 오류"); Move(f); assert(At(f, 0, 0) == "o3", "이동 결과 오류");
            var h = Fresh(); h.Players[0].Augments = ["hunter", "comeback"]; h.Players[0].Boost = 1; Put(h, 1, 0, "o3"); Pending(h, 2); Move(h);
            assert(h.Players[0].Boost == 1, "추격 본능 누적 오류");
            h.Players[0].Tokens[1].Returning = true; h.Players[0].Boost = 0; Pending(h, 1); Move(h, 1);
            assert(At(h, 0, 1) == "o3" && !h.Players[0].Tokens[1].Returning, "다시 출발 오류");
            var fin = Fresh(); fin.Players[0].Augments = ["finish"]; Put(fin, 0, 0, "o0"); Pending(fin, 1); Move(fin);
            assert(fin.Throws == 1 && fin.Players[0].FinishUsed, "완주의 기세 오류");
        });
        check("증윷 알까기: 첫 충돌·명중 후 자리 차지·방어·빗나감·짧은 당김 거부·시간 초과", () =>
        {
            var hit = JeungYut.SimulateFlick((0, 0), 1, 0, 650, [(200, 0, "first"), (400, 0, "second")]);
            assert(hit.Hit == "first" && JeungYut.SimulateFlick((0, 0), 1, 0, 80, [(200, 0, "first")]).Hit is null, "충돌 계산 오류");
            var s = Fresh(); s.Players[0].Augments = ["flick"]; Put(s, 0, 0, "o1"); Put(s, 1, 0, "o4"); s.Phase = JeungYut.FlickPhase;
            Put(s, 1, 0, "o1", "o2", "o3", "o4"); JeungYut.Act(s, Flick(0, 0, JeungYut.FlickMaxPull), Fixed);
            assert(At(s, 1, 0) == "home" && s.Players[0].Tokens[0].Path.SequenceEqual(["o1", "o2", "o3", "o4"]) && s.Active == 1 && s.Flick!.Outcome == "hit" &&
                s.Log.First(text => text.Contains("알까기")).Contains("턴 종료"), "알까기 명중은 상대 자리를 차지하고 턴 종료");
            Reject(() => JeungYut.Act(s, Flick(0, 0, JeungYut.FlickMaxPull), Fixed));
            var block = Fresh(); Put(block, 0, 0, "o1"); Put(block, 1, 0, "o4"); block.Players[1].Shields = 1; block.Phase = JeungYut.FlickPhase;
            JeungYut.Act(block, Flick(0, 0, JeungYut.FlickMaxPull), Fixed); assert(block.Throws == 1 && At(block, 1, 0) == "o4", "알까기 방어 오류");
            var miss = Fresh(); Put(miss, 0, 0, "o1"); Put(miss, 0, 1, "o1"); Put(miss, 0, 2, "o2"); Put(miss, 1, 0, "o4"); miss.Phase = JeungYut.FlickPhase;
            JeungYut.Act(miss, Flick(1, -JeungYut.FlickMaxPull, 0), Fixed);
            assert(At(miss, 0, 0) == "home" && At(miss, 0, 1) == "home" && At(miss, 0, 2) == "o2" && miss.Flick!.Outcome == "miss" && miss.Phase == JeungYut.Roll, "알까기 빗나감 오류");
            var four = JeungYut.Create(["A", "B", "C", "D"], true, Draw(0)); Put(four, 0, 0, "o1"); Put(four, 1, 0, "o5"); Put(four, 2, 0, "o4"); Put(four, 3, 0, "o3");
            four.Phase = JeungYut.FlickPhase; JeungYut.Act(four, Flick(0, 0, JeungYut.FlickMaxPull), Fixed);
            assert(At(four, 3, 0) == "home" && At(four, 2, 0) == "o4" && At(four, 1, 0) == "o5", "여러 상대 중 첫 충돌만 잡기");
            var bad = Fresh(); Put(bad, 0, 0, "o1"); Put(bad, 1, 0, "o4"); bad.Phase = JeungYut.FlickPhase; var before = Json(bad);
            foreach (var action in new[] { Flick(0, 0, 0), Flick(0, 0, JeungYut.FlickMinPull - .1), Flick(0, double.NaN, 80), Flick(0, 0, double.PositiveInfinity),
                new JeungYutAction { Type = "flick", Token = 0 }, Flick(3, 0, 90) })
            { Reject(() => JeungYut.Act(bad, action, Fixed)); assert(Json(bad) == before, "잘못된 알까기가 상태를 바꿈"); }
            JeungYut.Act(bad, new() { Type = "skipFlick" }, Fixed); assert(bad.Phase == JeungYut.Roll, "알까기 넘기기 오류");
            var late = Fresh(); Put(late, 0, 0, "o3"); Put(late, 1, 0, "o7"); late.Phase = JeungYut.FlickPhase; JeungYut.Act(late, new() { Type = "flickTimeout" }, Fixed);
            assert(late.Active == 1 && late.Phase != JeungYut.FlickPhase && At(late, 0, 0) == "o3" && late.Log.Any(text => text.Contains("알까기 시간 초과")), "알까기 시간 초과는 턴 종료");
            Reject(() => JeungYut.Act(late, new() { Type = "flickTimeout" }, Fixed));
        });
        check("증윷 도파민장아찌·어쩌라고아줌마·반찬맨", () =>
        {
            var s = Fresh(); s.Players[0].Turn = 5; Pick(s, "dopamine"); var p = s.Players[0];
            for (var turn = 5; turn <= 11; turn++) { p.Turn = turn; Pending(s, 2); assert(JeungYut.LegalMoves(s)[0].Steps == 3 && JeungYut.DopamineTurnsLeft(p) == 12 - turn, "도파민 버프 오류"); }
            p.Turn = 12; Pending(s, 2); assert(JeungYut.LegalMoves(s)[0].Steps == 1, "도파민 디버프 오류");
            p.Turn = 21; assert(JeungYut.DopamineDebuffTurnsLeft(p) == 1, "디버프 남은 턴 오류"); p.Turn = 22; assert(JeungYut.DopamineDebuffTurnsLeft(p) == 0, "디버프 종료 오류");
            var relief = Fresh(); relief.Players[0].Turn = 5; Pick(relief, "dopamine"); relief.Players[0].Turn = 12; Put(relief, 1, 0, "o1"); Put(relief, 1, 1, "o1"); Pending(relief, 2); Move(relief);
            assert(JeungYut.DopamineDebuffTurnsLeft(relief.Players[0]) == 9, "잡기로 디버프 감소 오류");
            var aunt = Fresh(); aunt.Active = 1; Pick(aunt, "aunt"); aunt.Active = 0; for (var id = 0; id < 4; id++) Put(aunt, 1, id, "o4");
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                aunt.Active = 0; Put(aunt, 0, 0, "o2"); Pending(aunt, 2); Move(aunt);
                assert(aunt.Bounce is { Owner: 0, Text: "어쩌라고!" } shrug && shrug.Path.SequenceEqual(["o2", "o3", "o4"]) && shrug.Tokens.SequenceEqual([0]), "어쩌라고: 공격한 말이 간 길과 돌아올 자리 기록");
                assert(aunt.Players[1].Immunity == 3 - attempt && aunt.Players[1].Tokens.All(t => JeungYut.Position(t) == "o4") && At(aunt, 0, 0) == "o2", "잡힘 면역 오류");
            }
            aunt.Active = 0; Pending(aunt, 2); Move(aunt); assert(aunt.Players[1].Tokens.All(t => JeungYut.Position(t) == "home"), "면역 소진 후 잡기 오류");
            var counts = new Dictionary<int, int>();
            for (var i = 0; i < 1600; i++) { var b = Fresh(); Pick(b, "banchan"); Roll(b, (i + .5) / 1600); var v = b.Pending[0].Value; counts[v] = counts.GetValueOrDefault(v) + 1; }
            assert(counts[5] == 33 && counts[1] + counts[2] + counts[3] == 1567 && !counts.ContainsKey(4) && !counts.ContainsKey(-1), "반찬맨 분포 오류");
            var mo = Fresh(); Pick(mo, "banchan"); Roll(mo, 0); assert(mo.Throws == 2, "반찬맨 모 두 번 더 오류");
        });
        check("증윷 성어말?·뒹학 집결", () =>
        {
            var counts = new Dictionary<string, int>();
            for (var i = 0; i < 1000; i++)
            {
                var s = Fresh(); s.Players[0].Augments = ["stutter"]; Pending(s, 2); Move(s, rng: Draw((i + .5) / 1000));
                counts[At(s, 0, 0)] = counts.GetValueOrDefault(At(s, 0, 0)) + 1;
            }
            assert(counts["o1"] == 150 && counts["o2"] == 700 && counts["o3"] == 150, "성어말? 확률 오류");
            var normal = Fresh(); Pending(normal, 2); Move(normal, rng: () => throw new Exception("확률 판정을 하면 안 됩니다.")); assert(At(normal, 0, 0) == "o2", "증강 없는 이동에 확률 판정");
            JeungYutState Recruit(string phase)
            {
                var s = Fresh(); var p = s.Players[0]; p.Augments = ["recruit"]; p.Tokens[0].Done = true; p.Tokens[1].Done = true;
                Put(s, 0, 2, "o5", "a1", "a2"); p.Tokens[3].Returning = true; s.Phase = phase; return s;
            }
            foreach (var phase in new[] { JeungYut.Roll, JeungYut.Move, JeungYut.FlickPhase })
            {
                var s = Recruit(phase);
                assert(JeungYut.RecruitOptions(s).SequenceEqual([new JeungYutRecruit(3, 2)]), "집결 선택지 오류");
                JeungYut.Act(s, new() { Type = "recruit", Reserve = 3, Target = 2 }, Fixed);
                assert(At(s, 0, 3) == "a2" && s.Players[0].RecruitUsed && s.Active == 1 && s.Players[1].Turn == 1, "집결 후 턴 종료 오류");
            }
            var used = Recruit(JeungYut.Roll); JeungYut.Act(used, new() { Type = "recruit", Reserve = 3, Target = 2 }, Fixed);
            Roll(used, 1.1 / 16); used.Players[0].Tokens[3].Path = []; assert(JeungYut.RecruitOptions(used).Count == 0, "집결 재사용 허용");
            var none = Recruit(JeungYut.Roll); none.Players[0].Tokens[1].Done = false; var before = Json(none);
            Reject(() => JeungYut.Act(none, new() { Type = "recruit", Reserve = 3, Target = 2 }, Fixed)); assert(Json(none) == before, "조건 미달 집결이 상태를 바꿈");
        });
        check("증윷 증강 76종 · 2~4인 무작위 판이 모두 끝나고 저장·복원돼도 같은 상태", () =>
        {
            assert(JeungYut.Augments.Length == 76 && JeungYut.Augments.Select(a => a.Id).Distinct().Count() == 76 && JeungYut.Augments.All(a => a.Id is not ("cat" or "chosen" or "catlover")), "증강 76종 · 고양이 증강 없음");
            Reject(() => JeungYut.Create(["혼자"], true, Fixed)); Reject(() => JeungYut.Create(["a", "b", "c", "d", "e"], true, Fixed));
            foreach (var count in new[] { 2, 3, 4 })
                for (var seed = 1u; seed <= 15; seed++)
                {
                    var n = seed; double Random() { n = n * 1664525 + 1013904223; return n / 4294967296.0; }
                    var s = JeungYut.Create([.. Enumerable.Range(1, count).Select(i => $"P{i}")], true, Random);
                    var actions = 0;
                    while (s.Winner is null && actions++ < 4000)
                    {
                        var recruits = JeungYut.RecruitOptions(s);
                        var drafter = s.Draft?.FindIndex(x => x is { Done: false }) ?? -1;
                        JeungYutAction action = s.Phase == JeungYut.DraftPhase
                                ? s.Draft![drafter]!.Stage == "jinx" ? new() { Type = "jinx", Player = drafter, Target = (drafter + 1) % count }
                                : new() { Type = "augment", Player = drafter, Id = s.Draft[drafter]!.Offers[0] }
                            : s.Phase == JeungYut.Augment ? new() { Type = "augment", Id = s.Offers[0] }
                            : s.Phase == JeungYut.JinxPhase ? new() { Type = "jinx", Target = (s.Active + 1) % count }
                            : recruits.Count > 0 ? new() { Type = "recruit", Reserve = recruits[0].Reserve, Target = recruits[0].Target }
                            : s.Phase == JeungYut.FlickPhase ? new() { Type = "skipFlick" }
                            : s.Throws > 0 ? new() { Type = "roll", Value = Random() < .5 ? 1 : 2 }
                            : JeungYut.LegalMoves(s) is [var first, ..] ? new() { Type = "move", Token = first.Token, Result = first.Result, Route = first.Route }
                            : throw new Exception($"{s.Phase}에서 멈춤");
                        JeungYut.Act(s, action, Random);
                        s = JsonSerializer.Deserialize<JeungYutState>(JsonSerializer.Serialize(s))!;
                    }
                    assert(s.Winner is not null && s.Players.All(p => JeungYut.DraftsOf(p) <= 3), $"{count}인 {seed}번 판이 끝나지 않음");
                }
        });
        check("증윷 선은 무작위 · 4인은 1 → 2 → 4 → 3 순서 · 2인전 징크스는 바로, 3인 이상은 지목", () =>
        {
            var firsts = new HashSet<int>();
            for (var k = 0; k < 4; k++)
            {
                var g = JeungYut.Create(["A", "B", "C", "D"], true, Draw((k + .5) / 4)); firsts.Add(g.First!.Value);
                assert(g.Active == g.First && g.Log.Contains($"{g.Players[g.First.Value].Name}님 선! 시계 방향으로 차례가 돌아갑니다."), "선 알림 오류");
            }
            assert(firsts.Count == 4, "선이 무작위가 아님");
            var s = JeungYut.Create(["A", "B", "C", "D"], true, Draw(0));
            for (var turn = 0; turn < 8; turn++) { assert(s.Active == new[] { 0, 1, 3, 2 }[turn % 4], "4인 차례 순서 오류"); Roll(s, 1.1 / 16); }
            assert(s.Players.Select(p => p.Turn).SequenceEqual([3, 2, 2, 2]) && s.Phase == JeungYut.DraftPhase, "선의 3번째 턴에 증강 선택");
            var two = Fresh(); Pick(two, "jinx"); assert(two.Players[1].JinxUntil == 3 && two.Phase != JeungYut.JinxPhase, "2인전 징크스 오류");
            two.Active = 1; two.Players[1].Turn = 1; two.Phase = JeungYut.Roll; two.Throws = 1; two.Pending = []; Roll(two, 15.1 / 16);
            assert(two.Pending[0].Value == 3, "징크스 중 윷이 걸로 바뀌지 않음");
            var three = JeungYut.Create(["A", "B", "C"], true, Draw(0)); Pick(three, "jinx"); assert(three.Phase == JeungYut.JinxPhase, "3인 징크스 지목 단계");
            Reject(() => JeungYut.Act(three, new() { Type = "jinx", Target = 0 }, Fixed)); JeungYut.Act(three, new() { Type = "jinx", Target = 2 }, Fixed);
            assert(three.Players[2].JinxUntil == 3 && three.Players[1].JinxUntil == 0 && three.Phase == JeungYut.Roll, "징크스 지목 오류");
        });
        check("증윷 증강 선택 시간 초과는 맨 앞 증강(이의있음! 제외)을 고르고 이어감", () =>
        {
            var s = JeungYut.Create(["A", "B", "C"], true, Draw(0)); s.Players[0].Turn = 2; s.Active = 2; Roll(s, 1.1 / 16);
            assert(s.Phase == JeungYut.DraftPhase, "증강 선택 시작");
            s.Draft![1]!.Offers = ["objection", "tower", "line"]; s.Draft[2]!.Offers = ["jinx", "tower", "line"];
            JeungYut.Act(s, new() { Type = "augment", Player = 0, Id = s.Draft[0]!.Offers.First(x => x is not ("objection" or "jinx" or "chance")) }, Fixed);
            JeungYut.Act(s, new() { Type = "draftTimeout" }, Fixed);
            assert(s.Draft is null && s.Phase != JeungYut.DraftPhase && s.Active == 0 && s.Players[1].Augments.Contains("tower") && s.Players[2].Augments.Contains("jinx") &&
                s.Players.Where((_, i) => i != 2).Any(p => p.JinxUntil > 0) && s.Players.All(p => p.Drafts == 1), "시간 초과 자동 선택 오류");
        });
        check("증윷 밤길 조심해·실손보험·등가교환·짐덩이와 복덩이", () =>
        {
            var s = Fresh(); Pick(s, "trap"); s.Players[0].Turn = 3; Put(s, 0, 0, "o3");
            assert(JeungYut.TrapOptions(s).SequenceEqual(["o3"]), "덫 위치 오류"); JeungYut.Act(s, new() { Type = "trap", Node = "o3" }, Fixed);
            assert(JeungYut.TrapOptions(s).Count == 0, "한 턴에 덫 두 번");
            s.Active = 1; Put(s, 1, 0, "o1"); Pending(s, 2); Move(s);
            assert(At(s, 1, 0) == "home" && At(s, 0, 0) == "home" && s.Traps.Count == 0, "덫에 멈춘 상대가 대기로 돌아가지 않음");
            var insured = Fresh(); insured.Active = 1; Pick(insured, "insurance"); insured.Active = 0; Put(insured, 0, 0, "o2"); Put(insured, 1, 0, "o1", "o2", "o3", "o4"); Pending(insured, 2); Move(insured);
            assert(At(insured, 1, 0) == "o3" && insured.Players[1].Insurance == 1 && !insured.Players[1].Tokens[0].Returning, "실손보험 오류");
            var trade = Fresh(); Put(trade, 0, 0, "o4"); Pick(trade, "trade");
            assert(trade.Players[0].Tokens.Count == 3 && trade.Players[0].Tokens.Select(t => t.Id).SequenceEqual([0, 1, 2]) && At(trade, 0, 0) == "o4", "등가교환 말 정리 오류");
            foreach (var t in trade.Players[0].Tokens) t.Done = true;
            JeungYut.CheckWin(trade, 0); assert(trade.Winner == 0 && trade.WinReason!.Contains("3개"), "말 3개 완주 승리");
            var bundle = Fresh(); Pick(bundle, "bundle"); assert(bundle.Players[0].Tokens.Count == 5 && bundle.Players[0].Sticks == 5, "짐덩이와 복덩이 오류");
            foreach (var t in bundle.Players[0].Tokens.Take(4)) t.Done = true;
            JeungYut.CheckWin(bundle, 0); assert(bundle.Winner is null, "말 5개 중 4개 완주로 승리");
        });
        check("증윷 방: 증강 선택은 각자 자리에서 동시에 · 시간 제한 없음 · 알까기는 마감 후 턴 종료", () =>
        {
            var start = DateTimeOffset.UnixEpoch;
            var room = new JeungYutRoom { Id = Guid.NewGuid(), Players = [new() { Id = "a" }, new() { Id = "b" }] };
            room.SetReady("a", true, Fixed); room.SetReady("b", true, Fixed);
            assert(room.LastMessage == "a님 선! 시계 방향으로 차례가 돌아갑니다.", "선 알림 오류");
            for (var guard = 0; room.Game!.Phase != JeungYut.DraftPhase && guard < 20; guard++)
                room.Act(room.CurrentPlayerId!, room.Revision, new() { Type = "roll" }, Draw(1.1 / 16), start);
            assert(room.Game.Phase == JeungYut.DraftPhase && room.Deadline is null, "증강 선택에는 마감 시각이 없음");
            var offer = room.Game.Draft![1]!.Offers.First(x => x != "objection");
            room.Act("b", 0, new() { Type = "augment", Id = offer }, Fixed, start + TimeSpan.FromSeconds(30));
            assert(room.Game.Draft![1]!.Done && room.Game.Players[1].Augments.Contains(offer) && room.Deadline is null, "차례가 아니어도 내 자리 증강 선택");
            Reject(() => room.Act("b", room.Revision, new() { Type = "augment", Id = offer }, Fixed, start));
            Reject(() => room.Act("a", room.Revision, new() { Type = "draftTimeout" }, Fixed, start));
            assert(!room.Expire(start + TimeSpan.FromDays(1), Fixed) && room.Game.Phase == JeungYut.DraftPhase, "오래 기다려도 자동 선택하지 않음");
            // A deadline left on a draft by an older version only goes away; nobody's augment is picked for them.
            room.Deadline = start;
            assert(room.Expire(start, Fixed) && room.Game.Phase == JeungYut.DraftPhase && room.Deadline is null && JeungYut.DraftsOf(room.Game.Players[0]) == 0, "예전 마감 시각은 지우기만 함");
            room.Act("a", room.Revision, new() { Type = "augment", Id = room.Game.Draft![0]!.Offers.First(x => x != "objection") }, Fixed, start);
            assert(room.Game.Phase != JeungYut.DraftPhase, "모두 고르면 이어서 진행");
            room.Game.Phase = JeungYut.FlickPhase; room.Deadline = start; var flicker = room.Game.Active;
            assert(room.Expire(start, Fixed) && room.Game.Active != flicker && room.Game.Log.Any(text => text.Contains("알까기 시간 초과")), "알까기 마감 후 턴 종료");
        });
        check("증윷 영역 전개: 고른 말이 두 차례 뒤 내 차례 시작까지 버티면 저장·복원을 거쳐도 승리", () =>
        {
            // A real room start (first player "a"), then every state goes through the same JSON as the room file.
            var store = new JeungYutStore(Path.Combine(root, "증윷 영역 전개"), Draw(0));
            var room = store.Create("a", "영역"); room = store.Join(room.Id, "b");
            store.SetReady(room.Id, "a", true); room = store.SetReady(room.Id, "b", true);
            assert(room.CurrentPlayerId == "a", "선 오류");
            var s = room.Game!; Pick(s, "domain"); Put(s, 0, 0, "o1", "o2", "o3"); s.Phase = JeungYut.Roll; s.Throws = 1;
            var options = JeungYut.SkillActions(s, null);
            assert(options.Count == 1 && options[0].Action is null, "말을 고르기 전에는 안내만");
            var use = JeungYut.SkillActions(s, 0).Single(o => o.Id == "domain").Action!;
            JeungYut.Act(s, use, Fixed);
            s = JsonSerializer.Deserialize<JeungYutState>(JsonSerializer.Serialize(s))!;
            assert(s.Players[0].Domain is { Token: 0, Node: "o3", Until: 3 } && JeungYut.Uses(s.Players[0], "domain") == 0, "영역 전개 사용 기록");
            assert(JeungYut.SkillActions(s, 0).All(o => o.Id != "domain"), "영역 전개는 판당 1회");
            for (var guard = 0; s.Winner is null && guard < 10; guard++)
            {
                if (s.Throws > 0) JeungYut.Act(s, new() { Type = "roll" }, Draw(1.1 / 16));
                else { var m = JeungYut.LegalMoves(s)[0]; JeungYut.Act(s, new() { Type = "move", Token = m.Token, Result = m.Result, Route = m.Route }, Fixed); }
                assert(JeungYut.LegalMoves(s).All(m => s.Active != 0 || m.Token != 0), "영역 전개한 말은 움직이지 않음");
                s = JsonSerializer.Deserialize<JeungYutState>(JsonSerializer.Serialize(s))!;
            }
            assert(s.Winner == 0 && s.WinReason == "영역 전개 · 두 차례 생존" && s.Players[0].Turn == 3, "두 차례 뒤 시작에 승리");
        });
        // The augment audit: every rule below was found broken in both the app and the web, and is fixed the same way in both.
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        List<string> Offerable(JeungYutState s) =>
            [.. ((IEnumerable<JeungYutAugment>)typeof(JeungYut).GetMethod("AvailableAugments", flags)!.Invoke(null, [s])!).Select(a => a.Id)];
        var exclusive = (string[][])typeof(JeungYut).GetField("Exclusive", flags)!.GetValue(null)!;
        check("증윷 히히 똥: 빽도로 똥 칸에 내려앉으면 덫이 아니라 그냥 멈춤", () =>
        {
            var s = Fresh(); s.Traps.Add(new() { Node = "o2", Owner = 1, Kind = "poop" });
            Put(s, 0, 0, "o1", "o2", "o3"); Put(s, 0, 1, "o1", "o2", "o3"); Pending(s, -1); Move(s);
            assert(At(s, 0, 0) == "o2" && At(s, 0, 1) == "o2" && s.Traps.Count == 1, "빽도로 똥 칸에 내려앉은 묶음이 대기로 감");
        });
        check("증윷 동시 증강 선택: 징크스 3턴 · 잠깐! 2턴 · 도파민 7턴 · 김첨지 6턴이 선이든 아니든 같음", () =>
        {
            // The draft opens at the first player's 3rd turn: that turn is under way, while the other seat's 3rd turn is still ahead.
            JeungYutState Drafting(params string?[] offers)
            {
                var s = Fresh(); s.First = 0; s.Active = 0; s.Players[0].Turn = 3; s.Players[1].Turn = 2; s.Phase = JeungYut.DraftPhase;
                s.Draft = [.. offers.Select(id => id is null ? null : new JeungYutDraftEntry { Offers = [id] })]; return s;
            }
            void Choose(JeungYutState s, int seat, string id) => JeungYut.Act(s, new() { Type = "augment", Player = seat, Id = id }, Fixed);
            var jinx = Drafting(null, "jinx"); Choose(jinx, 1, "jinx");
            assert(jinx.Players[0].JinxUntil == 5, "선에게 건 징크스가 3·4·5턴을 넘김");
            var jinxed = Drafting("jinx", null); Choose(jinxed, 0, "jinx");
            assert(jinxed.Players[1].JinxUntil == 5, "선이 아닌 사람에게 건 징크스가 3·4·5턴이 아님");
            var wait = Drafting(null, "wait"); Put(wait, 0, 0, "o1", "o2"); Choose(wait, 1, "wait");
            assert(wait.Players[0].Tokens[0].FrozenUntil == 4, "선의 말이 잠깐!으로 3·4턴보다 오래 묶임");
            var dopamine = Drafting(null, "dopamine"); Choose(dopamine, 1, "dopamine"); var d = dopamine.Players[1];
            d.Turn = 3; var first = JeungYut.DopamineTurnsLeft(d); d.Turn = 9; var last = JeungYut.DopamineTurnsLeft(d); d.Turn = 10;
            assert(first == 7 && last == 1 && JeungYut.DopamineTurnsLeft(d) == 0, "선이 아닌 사람의 도파민 버프가 7턴이 아님");
            var kim = Drafting("kim", "kim"); Choose(kim, 0, "kim"); Choose(kim, 1, "kim");
            assert(kim.Players[0].KimUntil == 8 && kim.Players[1].KimUntil == 8, "김첨지 기한이 선과 다른 사람에게 다름(둘 다 3~8턴)");
        });
        check("증윷 등가교환: 마라토너·선봉장 말이 사라지지 않고 번호를 따라감", () =>
        {
            var s = Fresh(); Put(s, 0, 2, "o1", "o2"); Pick(s, "vanguard"); Pick(s, "marathon"); Pick(s, "trade"); var p = s.Players[0];
            assert(p.Tokens.Count == 3 && p.Tokens.Select(t => t.Id).SequenceEqual([0, 1, 2]), "등가교환 후 말 번호");
            assert(p.Marathon == 2 && At(s, 0, 2) == "home" && p.Vanguard == 1 && At(s, 0, 1) == "o2", "마라토너·선봉장이 엉뚱한 말을 가리킴");
        });
        check("증윷 사단 합체·일렬횡대: 짐덩이(말 5개)로도 말 4개면 승리 · 등가교환과는 같이 안 나옴", () =>
        {
            var tower = Fresh(); Pick(tower, "bundle"); Pick(tower, "tower");
            foreach (var id in new[] { 0, 1, 2, 3 }) Put(tower, 0, id, "o1", "o2", "o3");
            JeungYut.CheckWin(tower, 0); assert(tower.Winner == 0, "5번째 말이 대기 중이면 사단 합체가 안 됨");
            var line = Fresh(); Pick(line, "bundle"); Pick(line, "line");
            Put(line, 0, 0, "o1"); Put(line, 0, 1, "o1", "o2"); Put(line, 0, 2, "o1", "o2", "o3"); Put(line, 0, 3, "o1", "o2", "o3", "o4");
            JeungYut.CheckWin(line, 0); assert(line.Winner == 0, "5번째 말이 대기 중이면 일렬횡대가 안 됨");
            var stacked = Fresh(); Pick(stacked, "line");
            Put(stacked, 0, 0, "o1"); Put(stacked, 0, 1, "o1", "o2"); Put(stacked, 0, 2, "o1", "o2"); Put(stacked, 0, 3, "o1", "o2", "o3");
            JeungYut.CheckWin(stacked, 0); assert(stacked.Winner is null, "말을 하나씩 세우지 않았는데 일렬횡대");
            var trade = Fresh(); Pick(trade, "trade"); assert(!Offerable(trade).Intersect(["tower", "line"]).Any(), "등가교환과 사단 합체·일렬횡대가 같이 나옴");
        });
        check("증윷 덫·빨간 버튼으로 죽은 말: 평화 협정·보호막 적용, 영혼·보호막은 사라지고 다시 출발", () =>
        {
            var trap = Fresh(); trap.Traps.Add(new() { Node = "o3", Owner = 1 }); Put(trap, 0, 0, "o1", "o2"); Pending(trap, 1); Move(trap);
            assert(At(trap, 0, 0) == "home" && trap.Players[0].Tokens[0].Returning && trap.Traps.Count == 0, "덫에 걸린 말이 다시 출발 대상이 아님");
            var calm = Fresh(); calm.Players[0].Augments.Add("peace"); calm.Traps.Add(new() { Node = "o3", Owner = 1 }); Put(calm, 0, 0, "o1", "o2"); Pending(calm, 1); Move(calm);
            assert(At(calm, 0, 0) == "o3", "덫이 평화 협정을 무시함");
            var shield = Fresh(); shield.Traps.Add(new() { Node = "o3", Owner = 1, Kind = "party" }); Put(shield, 0, 0, "o1", "o2"); shield.Players[0].Tokens[0].Shielded = true;
            Pending(shield, 1); Move(shield);
            assert(At(shield, 0, 0) == "o3" && !shield.Players[0].Tokens[0].Shielded, "파티 함정이 보호막을 무시함");
            var red = Fresh(); Put(red, 0, 0, "o5", "a1"); var t = red.Players[0].Tokens[0]; t.Soul = true; t.Shielded = true; Pick(red, "redbutton");
            assert(At(red, 0, 0) == "home" && !t.Soul && !t.Shielded && t.Returning, "빨간 버튼으로 보낸 내 말에 영혼·보호막이 남음");
        });
        check("증윷 대출·윷 맞히기로 차례를 건너뛰어도 메아리의 다음 사람은 두 번 함", () =>
        {
            var s = JeungYut.Create(["가", "나", "다"], true, Fixed); var b = s.Active; Pick(s, "echo");
            s.Players[b].Augments.Add("loan"); s.Players[b].Uses["loan"] = 2; JeungYut.Act(s, new() { Type = "loan" }, Fixed);
            var order = new List<int>();
            for (var k = 0; k < 6; k++) { s.Phase = JeungYut.FlickPhase; JeungYut.Act(s, new() { Type = "flickTimeout" }, Fixed); order.Add(s.Active); }
            var c = JeungYut.NextSeat(s, b); var a = JeungYut.NextSeat(s, c);
            assert(order.SequenceEqual([c, c, a, a, b, b]), $"메아리 차례 순서 오류: {string.Join(",", order)}");
        });
        check("증윷 독이 든 성배: 다시 던져 나온 모도 벌칙", () =>
        {
            var s = Fresh(); Pick(s, "reroll"); s.Players[0].Augments.Add("chalice"); JeungYut.Act(s, new() { Type = "chalice" }, Fixed);
            Put(s, 0, 1, "o1", "o2"); s.Pending = [new() { Id = 50, Value = 1 }]; s.Phase = JeungYut.Roll;
            JeungYut.Act(s, new() { Type = "reroll", Result = 50 }, Draw(0));
            assert(At(s, 0, 1) == "home" && s.Log.Any(x => x.Contains("독이 든 성배! 모가 나와")), "다시 던진 모에 성배 벌칙이 없음");
        });
        check("증윷 역전 찬스: 같이 가질 수 없는 증강이 함께 들어오지 않음 · 사신은 판에 하나", () =>
        {
            for (var seed = 0; seed < 400; seed++)
            {
                var s = Fresh(); var random = new Random(seed); s.Phase = JeungYut.Augment; s.Offers = ["chance"];
                JeungYut.Act(s, new() { Type = "augment", Id = "chance" }, random.NextDouble); var held = s.Players[0].Augments;
                assert(held.Count == 5 && !exclusive.Any(set => set.Count(held.Contains) > 1), $"역전 찬스로 함께 못 가질 증강: {string.Join(",", held)}");
            }
            var reaper = Fresh(); reaper.Players[1].Augments.Add("reaper"); assert(!Offerable(reaper).Contains("reaper"), "사신이 두 번 나옴");
        });
        check("증윷 암살자의 영혼: 묶음에 넣은 영혼은 한 번 발동하면 모두 사라짐", () =>
        {
            var s = Fresh(); Put(s, 1, 0, "o1", "o2", "o3"); Put(s, 1, 1, "o1", "o2", "o3"); s.Players[1].Tokens[0].Soul = true; s.Players[1].Tokens[1].Soul = true;
            Put(s, 0, 0, "o1", "o2"); Pending(s, 3); Move(s);
            assert(At(s, 0, 0) == "home" && s.Players[1].Tokens.All(t => !t.Soul), "영혼이 묶음에 남아 두 번 발동");
        });
        check("증윷 프렌드 실드·화톳불: 바로 뒤 칸에서 잡으러 온 말은 물러날 칸·부활 칸을 막지 않음", () =>
        {
            var friend = Fresh(); friend.Players[1].Augments.Add("friend"); Put(friend, 1, 0, "o1", "o2", "o3"); Put(friend, 1, 1, "o1", "o2", "o3");
            Put(friend, 0, 0, "o1", "o2"); Pending(friend, 1); Move(friend);
            assert(new[] { At(friend, 1, 0), At(friend, 1, 1) }.Order().SequenceEqual(["home", "o2"]), "바로 뒤에서 온 공격에 프렌드 실드가 안 됨");
            var fire = Fresh(); Put(fire, 1, 0, "o1", "o2", "o3"); fire.Players[1].Bonfire = new() { Node = "o2", Path = ["o1", "o2"], Ids = [0] };
            Put(fire, 0, 0, "o1", "o2"); Pending(fire, 1); Move(fire);
            assert(At(fire, 1, 0) == "o2" && fire.Players[1].Bonfire is null, "화톳불 칸에서 출발한 공격자 때문에 부활하지 않음");
        });
        check("증윷 묶인 말(잠깐!·영역 전개)은 알까기·8톤 트럭·시간 여행·비켜 비켜!로 움직이지 않음", () =>
        {
            var flick = Fresh(); Put(flick, 0, 0, "o1", "o2"); Put(flick, 1, 0, "o1", "o2", "o3", "o4"); flick.Players[0].Tokens[0].FrozenUntil = flick.Players[0].Turn;
            flick.Phase = JeungYut.FlickPhase; Reject(() => JeungYut.Act(flick, Flick(0, 0, 60), Fixed));
            var truck = Fresh(); Put(truck, 0, 0, "o1", "o2", "o3"); Put(truck, 0, 1, "o1", "o2", "o3"); truck.Players[0].Augments.AddRange(["truck", "timetravel"]);
            truck.Players[0].Uses["truck"] = 1; truck.Players[0].Uses["timetravel"] = 1; truck.Players[0].Tokens[0].FrozenUntil = truck.Players[0].Turn;
            assert(JeungYut.SkillActions(truck, 0).All(o => o.Action?.Type is not ("truck" or "timetravel")), "묶인 묶음에 트럭·시간 여행 버튼");
            var shove = Fresh(); shove.Players[0].Augments.Add("shove"); Put(shove, 1, 0, "o1", "o2", "o3", "o4", "o5"); shove.Players[1].Tokens[0].FrozenUntil = 5;
            Put(shove, 0, 0, "o1", "o2", "o3"); Pending(shove, 1); Move(shove);
            assert(At(shove, 1, 0) == "o5", "묶인 말이 비켜 비켜!로 밀림");
        });
        check("증윷 이도류: 두 번째 결과도 던진 결과에 남아 화면에 보임", () =>
        {
            var s = Fresh(); s.Players[0].Augments.Add("dual"); Roll(s, 3.1 / 16);
            assert(s.LastRoll is { Second: int } roll && s.Pending.Count == 2 && s.Pending[1].Value == roll.Second, "이도류 두 번째 결과가 기록되지 않음");
        });
        check("증윷 슬쩍!: 결과를 한 단계만 올리거나 내림", () =>
        {
            List<int> Steps(bool backdo, int value)
            {
                var s = JeungYut.Create(["청", "홍"], backdo, Fixed); s.Players[0].Augments.Add("sneak"); s.Players[0].Uses["sneak"] = 2; Pending(s, value);
                return [.. JeungYut.SkillActions(s, null).Where(o => o.Id == "sneak").Select(o => o.Action!.Value!.Value)];
            }
            assert(Steps(true, 1).SequenceEqual([-1, 2]) && Steps(true, 5).SequenceEqual([4]) && Steps(true, -1).SequenceEqual([1]) && Steps(true, 3).SequenceEqual([2, 4]), "슬쩍! 한 단계 오류");
            assert(Steps(false, 1).SequenceEqual([2]), "빽도 없는 판에서 도를 빽도로 바꿈");
        });
        check("증윷 같이 안 나오는 증강: 손은 눈보다·따라쟁이·외톨이 · 카니발리즘 · 모 아니면 도·반찬맨", () =>
        {
            foreach (var (held, never) in new (string Held, string[] Never)[]
            {
                ("hand", ["dual", "forward", "lucky7"]), ("copy", ["dual", "forward"]), ("loner", ["lucky7"]), ("lucky7", ["hand", "loner"]),
                ("cannibal", ["recruit", "piggy", "bonfire", "insurance", "friend"]), ("friend", ["cannibal"]),
                ("moordo", ["dual", "banchan", "trade", "bundle", "excess"]), ("banchan", ["dual", "trade", "bundle", "excess"]), ("dual", ["moordo", "banchan", "hand", "copy"]),
            })
            {
                var s = Fresh(); s.Players[0].Augments.Add(held);
                assert(!Offerable(s).Intersect(never).Any(), $"{held}와 {string.Join("·", Offerable(s).Intersect(never))}이(가) 같이 나옴");
            }
        });
        check("증윷 다시 출발: 알까기 빗나감·희생 등 어떤 죽음이든 2칸 더", () =>
        {
            var s = Fresh(); s.Players[0].Augments.Add("comeback"); Put(s, 0, 0, "o1", "o2"); s.Players[0].Augments.Add("sacrifice"); s.Players[0].Uses["sacrifice"] = 1;
            s.Phase = JeungYut.Roll; JeungYut.Act(s, new() { Type = "sacrifice", Token = 0 }, Fixed);
            s.Active = 0; Pending(s, 1); Move(s); assert(At(s, 0, 0) == "o3", "희생한 말이 다시 출발할 때 2칸 더 가지 않음");
        });
        check("증윷 방: 2~4인 준비·차례 검증·기권·승패 기록", () =>
        {
            var store = new JeungYutStore(Path.Combine(root, "증윷 저장소"), Fixed);
            Reject(() => store.Create("p0", " "));
            var room = store.Create("p0", "넷이서 윷");
            room = store.SetReady(room.Id, "p0", true); assert(room.Status == JeungYutStatus.Waiting, "혼자 시작함");
            foreach (var id in new[] { "p1", "p2", "p3" }) room = store.Join(room.Id, id);
            Reject(() => store.Join(room.Id, "p4"));
            foreach (var id in new[] { "p1", "p2", "p3" }) room = store.SetReady(room.Id, id, true);
            assert(room.Status == JeungYutStatus.Playing && room.Game!.Players.Count == 4 && room.CurrentPlayerId == "p1", "4인 시작 오류");
            Reject(() => store.Play(room.Id, "p0", room.Revision, new() { Type = "roll" }));
            Reject(() => store.Play(room.Id, "p1", room.Revision - 1, new() { Type = "roll" }));
            room = store.Play(room.Id, "p1", room.Revision, new() { Type = "roll" });
            assert(room.Game!.Pending.Count == 1 && room.LastMessage!.StartsWith("p1 · "), "던지기 저장 오류");
            var reread = new JeungYutStore(store.Folder).Rooms().Single();
            assert(JsonSerializer.Serialize(reread) == JsonSerializer.Serialize(room), "재실행 후 같은 판으로 복원");
            store.Leave(room.Id, "p2"); assert(store.Rooms().Single().Players.Count == 4, "진행 중 나가기로 게임 손실");
            room = store.Resign(room.Id, "p0", room.Revision);
            assert(room.Status == JeungYutStatus.Finished && room.Winners.SequenceEqual(["p1", "p2", "p3"]), "기권 후 승자 오류");
            var results = new GameResultStore(store.Folder).Results(GameResultStore.JeungYut);
            assert(results.Count == 1 && results[0].Players.Count == 4, "증윷 승패 기록 오류");
            store.Leave(room.Id, "p3"); room = store.Rooms().Single();
            assert(room.Status == JeungYutStatus.Waiting && room.Game is null && room.Players.Count == 3, "종료 후 나가기 초기화 오류");
            Reject(() => store.DeleteRoom(room.Id, "p1")); store.DeleteRoom(room.Id, "p0"); assert(store.Rooms().Count == 0, "방장 삭제 오류");
        });
    }
}
