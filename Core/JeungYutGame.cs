using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DDongVoid.Core;

public sealed record JeungYutAugment(string Id, string Icon, string Name, string Tier, string Kind, string Desc);
public sealed record JeungYutMove(int Token, int Result, string Route, int Steps, string To, int Count, List<string> Path);
public sealed record JeungYutRecruit(int Reserve, int Target);
public sealed record JeungYutSwapTarget(int Owner, int Token, string Node, int Count);
public sealed record JeungYutCopy(int From, int Value);
// An augment skill the player can use now; Action is null when it first needs a piece on the board picked.
public sealed record JeungYutSkill(string Id, string Label, JeungYutAction? Action);

public sealed class JeungYutToken
{
    public int Id { get; set; }
    public List<string> Path { get; set; } = [];
    public bool Done { get; set; }
    public bool Returning { get; set; }
    public bool Shielded { get; set; }
    public bool Soul { get; set; }
    public int FrozenUntil { get; set; }
}

public sealed class JeungYutDomain
{
    public int Token { get; set; }
    public string Node { get; set; } = "";
    public int Until { get; set; }
}

public sealed class JeungYutBonfire
{
    public string Node { get; set; } = "";
    public List<string> Path { get; set; } = [];
    public List<int> Ids { get; set; } = [];
}

public sealed class JeungYutPlayer
{
    public string Name { get; set; } = "";
    public int Turn { get; set; }
    public List<JeungYutToken> Tokens { get; set; } = [];
    public List<string> Augments { get; set; } = [];
    public int Shields { get; set; }
    public int Immunity { get; set; }
    public int? DopamineStart { get; set; }
    public int DopamineRelief { get; set; }
    public bool RecruitUsed { get; set; }
    public int Boost { get; set; }
    public int? LastValue { get; set; }
    public int TrapTurn { get; set; }
    public int JinxUntil { get; set; }
    public int Copies { get; set; }
    public bool SwapUsed { get; set; }
    public bool QuakeUsed { get; set; }
    public int Insurance { get; set; }
    public bool Rerolled { get; set; }
    public int DraftRerolls { get; set; } = 1;
    public bool StrideUsed { get; set; }
    public bool FinishUsed { get; set; }
    // Drafts are counted apart from augments, since 역전 찬스 hands out extra ones.
    public int? Drafts { get; set; }
    public int Skip { get; set; }
    public List<int> TurnValues { get; set; } = [];
    public Dictionary<string, int> Uses { get; set; } = [];
    public int? Sticks { get; set; }
    public int? Vanguard { get; set; }
    public int? Marathon { get; set; }
    public List<string>? Garlic { get; set; }
    public int? KimToken { get; set; }
    public int KimUntil { get; set; }
    public int? KimDoneTurn { get; set; }
    public int Coins { get; set; }
    public int CoupKills { get; set; }
    public List<int> CaughtBy { get; set; } = [];
    public List<int> Thrown { get; set; } = [];
    public int GaeCount { get; set; }
    public int GeolCount { get; set; }
    public int FishCount { get; set; }
    public int FishBonus { get; set; }
    public JeungYutDomain? Domain { get; set; }
    public JeungYutBonfire? Bonfire { get; set; }
    public int? ChaliceTurn { get; set; }
    public int? LastDanceTurn { get; set; }
    public string? WinBy { get; set; }
}

public sealed class JeungYutResult
{
    public int Id { get; set; }
    public int Value { get; set; }
}

public sealed class JeungYutRoll
{
    public int Id { get; set; }
    public int Owner { get; set; }
    public int Value { get; set; }
    public int Extra { get; set; }
    public bool Reroll { get; set; }
    // 이도류's second result from the same throw.
    public int? Second { get; set; }
}

public sealed class JeungYutFlick
{
    public int Id { get; set; }
    public int Owner { get; set; }
    public double FromX { get; set; }
    public double FromY { get; set; }
    public double ToX { get; set; }
    public double ToY { get; set; }
    public string? Hit { get; set; }
    public string SourceNode { get; set; } = "";
    public List<int> SourceTokens { get; set; } = [];
    public int Victim { get; set; } = -1;
    public List<int> VictimTokens { get; set; } = [];
    public string Outcome { get; set; } = "miss";
    // Why a hit was stopped (aunt · shield · heavy · peace · heaven), so the screen can say it.
    public string? Blocker { get; set; }
}

// An attack that was shrugged off (어쩌라고아줌마): the attacker's walk to the square, shown going there and back.
public sealed class JeungYutBounce
{
    public int Id { get; set; }
    public int Owner { get; set; }
    public List<int> Tokens { get; set; } = [];
    public List<string> Path { get; set; } = [];
    public string Text { get; set; } = "";
}

// A trap on the board: 밤길 조심해 (no kind), 말이오? 파티 (party · reward) or 히히 똥 (poop).
public sealed class JeungYutTrap
{
    public string Node { get; set; } = "";
    public int Owner { get; set; }
    public string? Kind { get; set; }
}

public sealed class JeungYutSnipe
{
    public string Node { get; set; } = "";
    public int Owner { get; set; }
}

public sealed class JeungYutReaper
{
    public string Node { get; set; } = "c";
    public int Owner { get; set; }
}

// One seat's part of the shared draft: its offers, its reroll, and whether it still has to pick (or name a jinx target).
public sealed class JeungYutDraftEntry
{
    public List<string> Offers { get; set; } = [];
    public int Rerolls { get; set; } = 1;
    public bool Done { get; set; }
    public string? Stage { get; set; }
}

// One request from a player, by type: roll · reroll · move · augment · draftReroll · draftTimeout · jinx · recruit · flick · skipFlick · flickTimeout ·
// trap · copy · swap · quake, and the augment skills dogs · loan · doberman · chalice · lastdance · hand · loner · snipe · sneak · baduk · throwhit ·
// timetravel · assassin · heaven · bonfire · sacrifice · truck · combo · domain.
public sealed class JeungYutAction
{
    public string Type { get; set; } = "";
    public int? Value { get; set; }
    public string? Id { get; set; }
    public int? Result { get; set; }
    public int? Token { get; set; }
    public string? Route { get; set; }
    public double? PullX { get; set; }
    public double? PullY { get; set; }
    public int? Reserve { get; set; }
    public int? Target { get; set; }
    public int? Owner { get; set; }
    public int? Player { get; set; }
    public string? Node { get; set; }
    public int? Steps { get; set; }
}

public sealed class JeungYutState
{
    public List<JeungYutPlayer> Players { get; set; } = [];
    public int? First { get; set; }
    public int Active { get; set; }
    public string Phase { get; set; } = JeungYut.Roll;
    public int Round { get; set; } = 1;
    public int Throws { get; set; } = 1;
    public List<JeungYutResult> Pending { get; set; } = [];
    public List<string> Offers { get; set; } = [];
    public List<JeungYutDraftEntry?>? Draft { get; set; }
    public List<JeungYutTrap> Traps { get; set; } = [];
    public List<JeungYutSnipe> Snipes { get; set; } = [];
    public JeungYutReaper? Reaper { get; set; }
    public bool Echo { get; set; }
    public bool EchoRepeat { get; set; }
    public List<string> Log { get; set; } = [];
    public int? Winner { get; set; }
    public string? WinReason { get; set; }
    public bool Backdo { get; set; } = true;
    public int NextId { get; set; } = 1;
    public JeungYutFlick? Flick { get; set; }
    public JeungYutRoll? LastRoll { get; set; }
    public JeungYutBounce? Bounce { get; set; }
    public int Revision { get; set; }
}

// The web 증윷 (augmented yut) rules ported as they are: the same board, throws, augments, shared drafts and log messages.
// Randomness comes only from the `rng` passed in, so tests can replay a game exactly.
public static class JeungYut
{
    public const string Roll = "roll", Move = "move", Augment = "augment", DraftPhase = "draft", JinxPhase = "jinx", FlickPhase = "flick", Won = "won";
    public const string Home = "home", Finish = "finish";
    public const double FlickMaxPull = 180, FlickMaxTravel = 760, FlickMinPull = 8, BoardSize = 640;
    public static readonly int[] Milestones = [3, 6, 9];
    public const int FlickSeconds = 3;
    // The room waits a little past the flick's seconds for slow shared folders. Drafts have no time limit in the app.
    public static readonly TimeSpan FlickGrace = TimeSpan.FromSeconds(5);

    public static readonly JeungYutAugment[] Augments =
    [
        new("tower", "♜", "사단 합체", "prism", "특수 승리", "판 위에서 내 말 4개를 한 칸에 업으면 즉시 승리합니다."),
        new("line", "⁙", "일렬횡대", "prism", "특수 승리", "판 위의 직선 경로에서 서로 다른 연속 4칸에 말을 하나씩 세우면 즉시 승리합니다."),
        new("choice", "⑫", "작지만 확실한", "gold", "운명 선택", "윷을 던지는 대신 도 또는 개를 직접 고릅니다. 윷·모는 나오지 않습니다."),
        new("flick", "↗", "알까기의 달인", "prism", "미니게임", "내 4·8·12…번째 턴에 알을 뒤로 당겨 발사! 당긴 길이로 파워를 조절합니다. 명중하면 상대 묶음을 잡고 그 자리로 옮겨 가며 턴이 끝나고, 빗나가면 내 묶음이 탈락해 대기로 돌아갑니다. 3초 안에 쏘지 않으면 턴이 끝납니다."),
        new("reroll", "⟳", "한 번 더 생각해", "silver", "행운", "매 턴 한 번, 도·개·걸·빽도 결과 하나를 다시 던질 수 있습니다. 도·개 선택 증강과 함께라면 다시 고릅니다."),
        new("shield", "♧", "든든한 호신부", "gold", "방어", "이번 판에 상대의 잡기 또는 알까기를 총 2회 막습니다. 잡으러 온 말은 이동 전 자리로 돌아갑니다."),
        new("stride", "⇉", "세 번째 큰 걸음", "silver", "기동", "내 3·6·9…번째 턴의 첫 전진 이동 거리가 1칸 늘어납니다."),
        new("hunter", "⌖", "추격 본능", "gold", "공격", "잡기에 성공할 때마다 다음 전진 이동 거리가 1칸 늘어납니다. 누적은 최대 2칸입니다."),
        new("solo", "♟", "나 홀로 산책", "silver", "기동", "업지 않은 말 하나를 도로 움직이면 1칸 더 갑니다."),
        new("comeback", "⤴", "다시 출발", "silver", "재기", "어떤 이유로든 죽어서 대기로 돌아간 말은 다시 출발할 때 딱 한 번 2칸 더 갑니다."),
        new("forward", "↑", "앞으로만", "silver", "안정", "내 빽도 결과가 모두 도로 바뀝니다."),
        new("finish", "⚑", "완주의 기세", "gold", "연계", "말을 완주시키면 추가 던지기 1회를 얻습니다. 한 턴에 한 번 발동합니다."),
        new("dopamine", "↟", "도파민장아찌", "gold", "선불 쾌감", "선택한 턴부터 내 7턴 동안 전진 이동 +1칸, 이후 10턴 동안 −1칸입니다. 상대 잡기·내 말 완주 한 번마다 디버프가 1턴 줄어듭니다. 버프 중 성공도 미리 차감하며, 디버프 종료 후 정상 이동합니다. 빽도는 그대로입니다."),
        new("aunt", "✋", "어쩌라고아줌마", "gold", "잡힘 면역", "잡히려는 순간 “어쩌라고” 하며 잡기·알까기를 총 3회 무시합니다. 업힌 묶음 전체를 보호하며, 한 번의 공격에 1회만 소모합니다."),
        new("banchan", "🍱", "반찬맨", "gold", "뜻밖의 한 상", "평소에는 도·개·걸만 나옵니다. 가끔 모가 나오면 두 번 더 던집니다! 윷·빽도는 나오지 않습니다."),
        new("stutter", "〰", "성어말?", "silver", "말 더듬기", "말을 더듬어서 전진 이동을 확정하면 +1칸 15%, −1칸 15%, 정상 이동 70%로 예정 목적지가 달라집니다. 실제 도착 칸에서 잡기·업기·완주를 판정합니다. 빽도는 그대로, 최소 이동은 0칸입니다."),
        new("trap", "⚠", "밤길 조심해", "gold", "함정", "내 3·6·9…번째 턴에 한 번, 내 말이 서 있는 칸에 덫을 놓습니다. 상대 말이 덫 칸에 멈추면 대기로 돌아가고 덫은 사라집니다. 덫은 최대 2개까지, 더 놓으면 가장 오래된 덫이 사라집니다."),
        new("shove", "⇇", "비켜 비켜!", "silver", "밀치기", "전진을 마친 내 말 바로 앞 칸에 상대 말이 있으면 그 묶음을 2칸 뒤로 밀어냅니다. 출발 직후의 말이나, 밀려날 칸에 다른 플레이어 말이 있으면 밀리지 않습니다."),
        new("jinx", "☁", "징크스", "gold", "저주", "고르는 순간 상대 한 명을 지목합니다. 그 플레이어는 다음 3턴 동안 윷·모가 나오면 걸로 바뀝니다."),
        new("copy", "⧉", "따라쟁이", "silver", "모방", "던지기 1회 대신 직전 플레이어가 마지막으로 던진 결과를 그대로 가져옵니다. 판당 3회, 윷·모를 따라 해도 추가 던지기는 없습니다."),
        new("swap", "⇄", "자리 바꿔줘", "prism", "역전", "내 완주 수가 상대보다 적을 때 판당 한 번! 판 위의 내 말과 상대 말의 자리를 맞바꿉니다. 사용하면 남은 이동·추가 던지기를 포기하고 턴이 끝납니다."),
        new("quake", "≋", "지진났다", "gold", "혼돈", "판당 한 번, 내 차례에 판 위의 모든 말(내 말 포함)을 1칸씩 뒤로 보냅니다. 밀려날 칸에 다른 플레이어 말이 있으면 그 말은 제자리에 남습니다."),
        new("insurance", "✚", "실손보험", "silver", "보험", "내 말이 잡히면 대기 대신 3번 칸에서 다시 출발합니다. 판당 2회, 3번 칸에 다른 플레이어 말이 있으면 보험이 적용되지 않습니다."),
        new("heavy", "⛰", "무거운 짐", "gold", "업기 강화", "2개 이상 업은 내 묶음은 일반 잡기로 잡히지 않습니다(알까기는 못 막음). 대신 업은 묶음은 2칸 이상 전진할 때 1칸 덜 갑니다."),
        new("piggy", "♞", "이리 오너라 업고 놀자", "gold", "집결", "고르는 순간 대기 중인 내 말을 모두 업은 채 도 칸에 세웁니다. 도 칸의 상대 말은 잡습니다."),
        new("garlic", "❦", "웅녀", "prism", "특수 승리", "고르는 순간 판의 무작위 칸 4곳에 내 마늘이 놓입니다. 내 말이 마늘 칸에 정확히 멈추면 줍고, 4개를 모두 모으면 즉시 승리합니다."),
        new("alone", "☝", "천상천하 유아독존", "prism", "특수 승리", "판 위의 말뭉치가 내 말 2개 이상을 업은 묶음 하나뿐이면 즉시 승리합니다. 상대 말이 판 위에 하나라도 있으면 안 됩니다."),
        new("kim", "☂", "시작 변환: 김첨지", "prism", "특수 승리", "고르는 순간 가장 앞선 내 말(없으면 대기 말)이 김첨지가 됩니다. 김첨지가 이번 턴을 포함해 내 6턴 안에 완주하면 즉시 승리합니다."),
        new("party", "✪", "말이오? 파티", "gold", "함정", "고르는 순간 판의 무작위 칸에 함정 6개와 보상 4개를 깝니다. 함정 칸에 멈춘 상대 말은 대기로 돌아가고(나는 안전), 보상 칸에 멈춘 말은 누구든 한 번 더 던집니다. 한 번 밟으면 사라집니다."),
        new("trade", "⚖", "등가교환", "gold", "교환", "고르는 순간 내 말 1개와 윷가락 1개를 없앱니다. 말 3개만 완주하면 이기지만, 윷가락 3개로 던져 윷은 나오지 않습니다(모 1/8 · 도 3/8 · 개 3/8 · 걸 1/8)."),
        new("bundle", "✤", "짐덩이와 복덩이", "gold", "교환", "고르는 순간 대기에 내 말 1개와 윷가락 1개를 더합니다. 말 5개를 모두 완주해야 하지만, 윷가락 5개로 던져 모가 자주 나옵니다(5개가 모두 같은 면이면 모)."),
        new("truck", "⛟", "8톤 트럭", "gold", "돌진", "판당 1회, 업은 내 묶음(2개 이상)을 골라 앞 칸에 말이 나올 때까지 직진시킵니다. 출발·도착 칸에서는 멈춥니다. 사용하면 턴이 끝납니다."),
        new("combo", "✸", "3단 합체 필살기!!!", "prism", "필살기", "판당 1회, 3개 이상 업은 내 묶음을 골라 판 위의 다른 모든 말뭉치(내 다른 말 포함)를 대기로 보냅니다. 사용하면 턴이 끝납니다."),
        new("dogs", "✱", "개들을 풀어라", "silver", "보급", "내 차례에 개 결과를 하나 얻습니다. 판당 3회, 던지기는 쓰지 않습니다."),
        new("excess", "⚅", "과유불급", "gold", "윷가락", "윷가락 6개로 던집니다. 앞면 0개는 모, 5개는 윷, 6개는 꽝(아무것도 못 함)입니다."),
        new("nme", "☄", "나만 아니면 돼~", "gold", "재앙", "고르는 순간 무작위 상대 한 명의 판 위 말을 모두 대기로 보냅니다."),
        new("loan", "₩", "대출", "silver", "선불", "판당 2회, 던지기 기회를 하나 얻는 대신 다음 내 차례를 한 번 건너뜁니다."),
        new("doberman", "❋", "도베르만", "gold", "보급", "판당 1회, 지금까지 내가 던져 낸 개의 수만큼 모를 얻습니다(최대 3개)."),
        new("sniper", "⌖", "명사수", "gold", "저격", "던지기 기회 하나를 써서 상대 말이 있는 칸을 조준합니다. 다음 내 차례가 시작되면 그 칸의 모든 말이 대기로 돌아갑니다."),
        new("moordo", "⇅", "모 아니면 도", "gold", "운명", "던지면 모 아니면 도만 나옵니다(모 1/4 · 도 3/4)."),
        new("baduk", "●", "바둑", "gold", "포위", "판당 1회, 한 줄 위에 놓인 내 두 말뭉치 사이의 상대 말을 모두 대기로 보내고, 잡은 말 수만큼(최대 3) 던지기 기회를 얻습니다."),
        new("vanguard", "♜", "변환: 선봉장", "gold", "변환", "고르는 순간 가장 앞선 내 말이 선봉장이 됩니다. 선봉장이 판 위에 있는 동안 내 모든 전진이 1칸 늘어납니다."),
        new("reaper", "☠", "사신", "prism", "소환", "고르는 순간 중앙에 죽지 않는 사신을 부릅니다. 내 차례가 시작될 때마다 사신이 가장 가까운 상대 말 쪽으로 1칸 움직이고, 도착한 칸의 상대 말을 대기로 보냅니다."),
        new("backcow", "♉", "소 뒷걸음질", "prism", "특수 승리", "빽도로 상대의 1번 말을 잡으면 즉시 승리합니다."),
        new("hand", "☜", "손은 눈보다 빠르다", "gold", "조작", "판당 1회, 던지기 대신 원하는 결과(빽도~모)를 냅니다. 윷·모면 한 번 더 던집니다."),
        new("sneak", "↺", "슬쩍!", "silver", "조작", "판당 2회, 아직 쓰지 않은 내 결과 하나를 한 단계 올리거나 내립니다(빽도 ↔ 도 ↔ 개 ↔ 걸 ↔ 윷 ↔ 모)."),
        new("timetravel", "⌛", "시간 여행", "silver", "이동", "판당 1회, 판 위 내 말뭉치를 지나온 길로 1~3칸 되돌립니다. 도착한 칸의 상대 말은 잡습니다."),
        new("score", "♫", "악보가 완성되었다!", "prism", "특수 승리", "이번 판에서 내가 빽도·도·개·걸·윷·모를 모두 한 번 이상 던져 내면 즉시 승리합니다."),
        new("assassin", "†", "암살자의 영혼", "gold", "함정", "판당 2회, 판 위 내 말뭉치에 영혼을 넣습니다. 그 말을 지나쳐 가는 상대 말뭉치는 대기로 돌아가고 영혼은 사라집니다."),
        new("fisher", "⚓", "어부지리", "silver", "보급", "내 차례가 아닐 때 다른 사람들끼리 말을 잡으면 그 수를 세어, 2개마다 다음 내 차례 시작에 개를 얻습니다."),
        new("loner", "①", "외톨이", "silver", "조작", "판당 3회, 던지기 대신 윷가락 하나만 엎어진 걸을 냅니다."),
        new("throwhit", "➶", "윷을 잘 던져봐", "gold", "방해", "판당 1회, 상대 한 명을 윷으로 맞혀 그 플레이어의 차례를 두 번 건너뛰게 합니다."),
        new("dual", "⚔", "이도류", "gold", "던지기", "한 번 던질 때 결과가 2개씩 나옵니다. 대신 모는 도로 바뀝니다."),
        new("objection", "‼", "이의있음!", "silver", "재선택", "고르는 순간 취소되고, 이번 증강 선택을 새 선택지로 다시 합니다."),
        new("jajinmori", "♩", "자진모리 장단", "silver", "리듬", "걸이 2번 나올 때마다 개를 하나 더 얻습니다."),
        new("heaven", "◍", "천상의 보호막", "silver", "방어", "판당 1회, 판 위 내 말뭉치 하나에 보호막을 씌웁니다. 한 번 잡히거나 죽을 때 버팁니다."),
        new("redbutton", "⏺", "크고 빨간 버튼", "gold", "재앙", "고르는 순간 두 대각선 지름길(중앙 포함)에 있는 모든 말을 대기로 보냅니다. 내 말도 예외 없습니다."),
        new("friend", "⚭", "프렌드 실드", "silver", "방어", "업힌 내 묶음이 잡히면 1개만 대기로 가고, 나머지는 1칸 뒤로 물러나 살아남습니다."),
        new("bonfire", "♨", "화톳불", "gold", "부활", "판당 1회, 판 위 내 말뭉치 자리에 화톳불을 놓습니다. 그 말들이 죽으면 화톳불 자리에서 부활하고 화톳불은 꺼집니다."),
        new("sacrifice", "✝", "희생", "silver", "방어", "판당 1회, 판 위 내 말 하나를 대기로 보내고, 판 위 내 다른 모든 말에 한 번 버티는 보호막을 씌웁니다."),
        new("poop", "◉", "히히 똥!", "silver", "방해", "고르는 순간 무작위 칸 3곳에 똥을 쌉니다. 상대 말이 이동하다 똥을 밟으면 그 칸에서 멈추고 똥은 치워집니다."),
        new("lucky7", "7", "777", "prism", "특수 승리", "한 차례 안에 같은 결과를 3번 던져 내면 즉시 승리합니다."),
        new("lonely", "☹", "나만 친구 없어", "prism", "특수 승리", "이 증강을 고른 뒤 다른 모든 플레이어에게 한 번씩 내 말이 잡히면 즉시 승리합니다."),
        new("cult", "⛧", "마신 소환", "prism", "특수 승리", "내 차례가 시작될 때마다 판 위 내 말 수만큼 의식 코인을 얻습니다. 12개를 모으면 즉시 승리합니다."),
        new("coup", "⚒", "무신정변", "prism", "특수 승리", "이 증강을 고른 뒤 상대 말을 4개 잡으면 즉시 승리합니다."),
        new("treason", "♛", "역모", "silver", "공격", "나보다 완주를 많이 한 플레이어의 말을 잡으면 한 번 더 던집니다."),
        new("wait", "⏸", "잠깐!", "gold", "방해", "고르는 순간 가장 앞선 상대 말뭉치를 그 주인의 다음 2턴 동안 묶어 둡니다."),
        new("peace", "☮", "평화 협정", "gold", "방어", "나는 상대 말을 잡을 수 없고, 상대도 내 말을 잡거나 증강으로 죽일 수 없습니다. 서로의 말이 있는 칸으로는 이동할 수 없습니다."),
        new("chalice", "♆", "독이 든 성배", "gold", "도박", "내 차례마다 한 번, 던지기 기회 3개를 얻을 수 있습니다. 대신 그 차례에 모가 나오면 판 위 내 말이 모두 대기로 가고 턴이 끝납니다."),
        new("lastdance", "♪", "라스트 댄스", "gold", "도박", "판당 1회, 던지기 기회 2개를 얻고 이번 턴 전진 거리가 2배가 됩니다. 턴이 끝나면 판 위 내 말이 모두 대기로 돌아갑니다."),
        new("echo", "≈", "메아리의 형상", "gold", "시간", "고른 차례부터 모든 플레이어가 차례를 두 번씩 연달아 합니다."),
        new("marathon", "⚐", "변환: 마라토너", "prism", "특수 승리", "고르는 순간 대기 중인 내 말 하나가 마라토너가 됩니다. 마라토너가 완주하면 즉시 승리합니다."),
        new("chance", "❖", "역전 찬스", "prism", "보너스", "고르는 순간 무작위 증강 4개를 더 얻습니다."),
        new("domain", "⬚", "영역 전개", "prism", "특수 승리", "판당 1회, 판 위 내 말 하나를 그 자리에 묶어 둡니다. 그 말이 내 두 차례 뒤 시작까지 그 자리에서 살아남으면 즉시 승리합니다."),
        new("cannibal", "☗", "카니발리즘", "silver", "공격", "내 말끼리 업지 못하는 대신, 내 말이 있는 칸에 멈추면 그 말을 대기로 보내고 한 번 더 던집니다."),
        new("recruit", "♙", "뒹학 사람좀 모아봐", "gold", "일회 집결", "내 말이 정확히 2개 완주한 상태에서 판당 딱 한 번! 창고의 말 하나를 달리고 있는 내 말에 업습니다. 사용하면 남은 이동·추가 던지기를 포기하고 즉시 턴이 끝납니다."),
    ];
    // Rooms saved before an augment was retired (고양이·간택·애묘인) still name it, so show a placeholder instead of crashing.
    public static JeungYutAugment AugmentOf(string id) => Augments.FirstOrDefault(a => a.Id == id) ?? new(id, "?", "사라진 증강", "silver", "없음", "더 이상 쓰지 않는 증강입니다. 아무 효과가 없습니다.");
    public static readonly IReadOnlyDictionary<string, int> UsesPerGame = new Dictionary<string, int>
    {
        ["dogs"] = 3, ["loan"] = 2, ["doberman"] = 1, ["baduk"] = 1, ["hand"] = 1, ["sneak"] = 2, ["timetravel"] = 1, ["assassin"] = 2, ["loner"] = 3,
        ["throwhit"] = 1, ["heaven"] = 1, ["bonfire"] = 1, ["sacrifice"] = 1, ["truck"] = 1, ["combo"] = 1, ["lastdance"] = 1, ["domain"] = 1,
    };

    // 20 outer points counter-clockwise from the start (bottom right), then the two diagonals through the center.
    public static readonly IReadOnlyDictionary<string, (double X, double Y)> Nodes = BuildNodes();
    private static Dictionary<string, (double X, double Y)> BuildNodes()
    {
        var nodes = new Dictionary<string, (double X, double Y)>();
        for (var i = 0; i < 20; i++)
            nodes["o" + i] = i <= 5 ? (560, 560 - i * 96) : i <= 10 ? (560 - (i - 5) * 96, 80) : i <= 15 ? (80, 80 + (i - 10) * 96) : (80 + (i - 15) * 96, 560);
        foreach (var (id, x, y) in new[] { ("a1", 480, 160), ("a2", 400, 240), ("c", 320, 320), ("a4", 240, 400), ("a5", 160, 480),
            ("b1", 160, 160), ("b2", 240, 240), ("b4", 400, 400), ("b5", 480, 480) })
            nodes[id] = (x, y);
        return nodes;
    }
    public static readonly string[][] Lines =
    [
        ["o0", "o1", "o2", "o3", "o4", "o5"], ["o5", "o6", "o7", "o8", "o9", "o10"],
        ["o10", "o11", "o12", "o13", "o14", "o15"], ["o15", "o16", "o17", "o18", "o19", "o0"],
        ["o5", "a1", "a2", "c", "a4", "a5", "o15"], ["o10", "b1", "b2", "c", "b4", "b5", "o0"],
    ];
    private static readonly Dictionary<string, HashSet<string>> Adjacent = BuildAdjacent();
    private static Dictionary<string, HashSet<string>> BuildAdjacent()
    {
        var adj = new Dictionary<string, HashSet<string>>();
        foreach (var line in Lines)
            for (var i = 0; i + 1 < line.Length; i++)
            {
                (adj.TryGetValue(line[i], out var a) ? a : adj[line[i]] = []).Add(line[i + 1]);
                (adj.TryGetValue(line[i + 1], out var b) ? b : adj[line[i + 1]] = []).Add(line[i]);
            }
        return adj;
    }
    private static readonly string[] Diagonal = ["a1", "a2", "c", "a4", "a5", "b1", "b2", "b4", "b5"];
    private static readonly Dictionary<string, string> Next = new()
    {
        ["a1"] = "a2", ["a2"] = "c", ["a4"] = "a5", ["a5"] = "o15", ["b1"] = "b2", ["b2"] = "c", ["b4"] = "b5", ["b5"] = "o0",
    };
    private static readonly Dictionary<string, string> Back = new()
    {
        ["a1"] = "o5", ["a2"] = "a1", ["c"] = "a2", ["a4"] = "c", ["a5"] = "a4", ["b1"] = "o10", ["b2"] = "b1", ["b4"] = "c", ["b5"] = "b4",
    };

    public static bool OnBoard(string node) => Nodes.ContainsKey(node);
    private static bool OnBoard(JeungYutToken t) => OnBoard(Position(t));
    public static string Position(JeungYutToken t) => t.Done ? Finish : t.Path.Count > 0 ? t.Path[^1] : Home;
    public static bool Has(JeungYutState s, int p, string id) => s.Players[p].Augments.Contains(id);
    public static string Label(int value) => value switch { -1 => "빽도", 0 => "꽝", 1 => "도", 2 => "개", 3 => "걸", 4 => "윷", 5 => "모", _ => "" };
    public static string SquareLabel(string node) => node == "c" ? "중앙" : node == "o0" ? "출발·도착 칸" : node.StartsWith('o') ? $"{node[1..]}번 칸" : "지름길 칸";
    public static string FirstCall(string name) => name == "나" ? "내가" : $"{name}님";
    // The web's player cards sit 1 top-left, 2 top-right, 3 bottom-left, 4 bottom-right, so clockwise around the board is 1 → 2 → 4 → 3.
    public static int[] TurnOrder(int n) => n == 4 ? [0, 1, 3, 2] : [.. Enumerable.Range(0, n)];
    public static int NextSeat(JeungYutState s, int i) { var order = TurnOrder(s.Players.Count); return order[(Array.IndexOf(order, i) + 1) % order.Length]; }
    private static int PreviousSeat(JeungYutState s, int i) { var order = TurnOrder(s.Players.Count); return order[(Array.IndexOf(order, i) + order.Length - 1) % order.Length]; }
    public static int Uses(JeungYutPlayer p, string id) => p.Uses.GetValueOrDefault(id);
    public static int DraftsOf(JeungYutPlayer p) => p.Drafts ?? p.Augments.Count;

    // Whose turn is being played: during the shared draft that is the first player, even while another seat picks as the active one.
    private static int TurnHolder(JeungYutState s) => s.Phase == DraftPhase ? s.First ?? s.Active : s.Active;
    // The turn that counts as "now" for seat i: the one being played, or else that seat's next turn.
    private static int TurnNow(JeungYutState s, int i) => s.Players[i].Turn + (i == TurnHolder(s) ? 0 : 1);
    public static int DopamineTurnsLeft(JeungYutPlayer p) =>
        p.Augments.Contains("dopamine") && p.DopamineStart is int start ? Math.Clamp(7 - (p.Turn - start), 0, 7) : 0;
    public static int DopamineDebuffTurnsLeft(JeungYutPlayer p)
    {
        if (!p.Augments.Contains("dopamine") || p.DopamineStart is not int start) return 0;
        var elapsed = Math.Max(0, p.Turn - start - 7);
        return Math.Max(0, 10 - elapsed - p.DopamineRelief);
    }
    private static void RelieveDopamine(JeungYutState s, int owner, string reason)
    {
        var p = s.Players[owner]; var left = DopamineDebuffTurnsLeft(p);
        if (left == 0) return;
        p.DopamineRelief++;
        Note(s, $"{p.Name} · {reason}! 도파민 디버프 1턴 감소 ({left - 1}턴 남음)");
    }

    private static JeungYutPlayer NewPlayer(string name) => new()
    {
        Name = name, Tokens = [.. Enumerable.Range(0, 4).Select(id => new JeungYutToken { Id = id })],
    };
    public static JeungYutState Create(IReadOnlyList<string> names, bool backdo, Func<double> rng)
    {
        if (names.Count is < 2 or > 4) throw new ArgumentException("개인전은 2~4명으로 진행합니다.");
        var first = (int)Math.Floor(rng() * names.Count);
        var s = new JeungYutState { Players = [.. names.Select(NewPlayer)], First = first, Active = first, Backdo = backdo };
        Note(s, $"{FirstCall(s.Players[first].Name)} 선! 시계 방향으로 차례가 돌아갑니다.");
        BeginTurn(s, rng); return s;
    }
    private static void Note(JeungYutState s, string message)
    {
        s.Log.Insert(0, message);
        if (s.Log.Count > 40) s.Log.RemoveRange(40, s.Log.Count - 40);
    }
    private static List<string> Sample(IEnumerable<string> pool, int n, Func<double> rng)
    {
        var a = pool.ToList(); var picked = new List<string>();
        while (picked.Count < n && a.Count > 0)
        {
            var i = (int)Math.Floor(rng() * a.Count);
            picked.Add(a[i]); a.RemoveAt(i);
        }
        return picked;
    }
    // Augments in one set are never offered to a player who holds another from it, because one would override or break the other.
    private static readonly string[][] Exclusive =
    [
        ["choice", "banchan", "moordo"], ["choice", "dual"], ["trade", "bundle", "excess"],
        // Throw rules that replace the sticks, or turn 모 into 도.
        ["moordo", "banchan", "trade", "bundle", "excess"], ["dual", "moordo", "banchan"],
        // A picked result would skip 이도류 · 앞으로만, or hand 777 a sure win.
        ["hand", "dual"], ["hand", "forward"], ["hand", "lucky7"], ["copy", "dual"], ["copy", "forward"], ["loner", "lucky7"],
        // Ways of stacking my own pieces that 카니발리즘 forbids.
        ["cannibal", "recruit"], ["cannibal", "piggy"], ["cannibal", "bonfire"], ["cannibal", "insurance"], ["cannibal", "friend"],
        // Three pieces can never make four.
        ["trade", "tower"], ["trade", "line"],
    ];
    private static IEnumerable<JeungYutAugment> AvailableAugments(JeungYutState s)
    {
        var p = s.Players[s.Active];
        return Augments.Where(a => !Has(s, s.Active, a.Id) && !Exclusive.Any(set => set.Contains(a.Id) && set.Any(other => other != a.Id && Has(s, s.Active, other)))
            && !(a.Id == "score" && !s.Backdo) && !(a.Id == "marathon" && !p.Tokens.Any(t => Position(t) == Home))
            // The board holds one reaper.
            && !(a.Id == "reaper" && s.Players.Any(q => q.Augments.Contains("reaper"))));
    }
    // Runs fn as if seat i were the active player, so augment code written for "my turn" works during the shared draft.
    private static T As<T>(JeungYutState s, int i, Func<T> fn)
    {
        var previous = s.Active; s.Active = i;
        try { return fn(); } finally { s.Active = previous; }
    }
    private static void As(JeungYutState s, int i, Action fn) => As(s, i, () => { fn(); return 0; });
    private static List<string> DraftOffers(JeungYutState s, int i, Func<double> rng, List<string>? exclude = null) =>
        As(s, i, () => Sample(AvailableAugments(s).Select(a => a.Id).Where(id => exclude is null || !exclude.Contains(id)), 3, rng));
    private static void StartDraft(JeungYutState s, int round, Func<double> rng)
    {
        s.Draft = [.. s.Players.Select((p, i) => DraftsOf(p) < round ? new JeungYutDraftEntry { Offers = DraftOffers(s, i, rng) } : null)];
        s.Phase = DraftPhase; Note(s, $"{round}번째 증강 선택! 모두 동시에 고릅니다.");
    }
    // Picks, rerolls and jinx targets during the shared draft; each player acts for their own seat.
    private static void DraftAct(JeungYutState s, JeungYutAction action, Func<double> rng)
    {
        if (action.Type == "draftTimeout")
        {
            // Time is up: whoever is still choosing gets their first offer (skipping 이의있음!, which would only redraw), and a pending jinx lands on the leader.
            for (var i = 0; i < s.Draft!.Count; i++)
            {
                var entry = s.Draft[i];
                if (entry is null || entry.Done || s.Winner is not null) continue;
                var p = s.Players[i]; var seat = i;
                As(s, i, () =>
                {
                    if (entry.Stage is null)
                    {
                        var id = entry.Offers.FirstOrDefault(x => x != "objection") ?? entry.Offers[0];
                        p.Drafts = DraftsOf(p) + 1; GainAugment(s, id, rng); Note(s, $"{p.Name} · 시간 초과! {AugmentOf(id).Name} 자동 선택");
                        if (id == "jinx") entry.Stage = "jinx";
                    }
                    if (entry.Stage == "jinx") { ApplyJinx(s, s.Players.Count > 2 ? JinxTarget(s) : 1 - seat); entry.Stage = null; }
                    entry.Done = true;
                });
                CheckAll(s);
            }
            if (s.Winner is null) { s.Draft = null; Note(s, "시간이 다 되어 남은 증강을 자동으로 골랐습니다. 게임을 이어갑니다."); AfterDraft(s); }
            s.Revision++; return;
        }
        var seatIndex = action.Player ?? s.Active;
        var mine = seatIndex >= 0 && seatIndex < s.Draft!.Count ? s.Draft[seatIndex] : null;
        if (mine is null) throw new ArgumentException("이번 증강 선택에 참여하지 않습니다.");
        if (mine.Done) throw new ArgumentException("이미 증강을 골랐습니다. 다른 플레이어를 기다려 주세요.");
        var me = s.Players[seatIndex];
        As(s, seatIndex, () =>
        {
            if (action.Type == "draftReroll")
            {
                if (mine.Stage is not null || mine.Rerolls <= 0) throw new ArgumentException("증강 재선택을 사용할 수 없습니다.");
                mine.Rerolls--; mine.Offers = DraftOffers(s, seatIndex, rng, mine.Offers);
            }
            else if (action.Type == "jinx")
            {
                if (mine.Stage != "jinx" || action.Target is not int target || target == seatIndex || target < 0 || target >= s.Players.Count)
                    throw new ArgumentException("징크스를 걸 상대를 고르세요.");
                ApplyJinx(s, target); mine.Stage = null; mine.Done = true;
            }
            else if (action.Type == "augment")
            {
                if (mine.Stage is not null || action.Id is null || !mine.Offers.Contains(action.Id)) throw new ArgumentException("선택할 수 없는 증강입니다.");
                if (action.Id == "objection") { Note(s, $"{me.Name} · 이의있음! 증강을 다시 고릅니다."); mine.Offers = DraftOffers(s, seatIndex, rng); mine.Rerolls = 1; return; }
                me.Drafts = DraftsOf(me) + 1; GainAugment(s, action.Id, rng); Note(s, $"{me.Name}의 증강: {AugmentOf(action.Id).Name}");
                if (action.Id == "jinx" && s.Players.Count > 2) mine.Stage = "jinx";
                else { if (action.Id == "jinx") ApplyJinx(s, 1 - seatIndex); mine.Done = true; }
            }
            else throw new ArgumentException("모두 증강을 고르는 중입니다. 고른 뒤 이어서 진행합니다.");
        });
        CheckAll(s);
        if (s.Winner is null && s.Draft!.All(x => x is null || x.Done)) { s.Draft = null; Note(s, "모두 증강을 골랐습니다. 게임을 이어갑니다."); AfterDraft(s); }
        s.Revision++;
    }
    // Every draft comes with its own reroll; an unused one does not carry over.
    private static void Draft(JeungYutState s, Func<double> rng)
    {
        s.Players[s.Active].DraftRerolls = 1; s.Offers = Sample(AvailableAugments(s).Select(a => a.Id), 3, rng); s.Phase = Augment;
    }
    private static void BeginTurn(JeungYutState s, Func<double> rng)
    {
        for (var guard = 0; s.Players[s.Active].Skip > 0 && guard < 12; guard++)
        {
            // The next seat starts its own pair of 메아리 turns, so it does not lose its second one.
            var q = s.Players[s.Active]; q.Skip--; Note(s, $"{q.Name} · 차례를 건너뜁니다."); s.Active = NextSeat(s, s.Active); s.Round++; s.EchoRepeat = false;
        }
        var p = s.Players[s.Active];
        p.Turn++; p.Rerolled = false; p.StrideUsed = false; p.FinishUsed = false; p.TurnValues = []; s.Throws = 1; s.Pending = []; s.Flick = null;
        Note(s, $"{p.Name} · {p.Turn}번째 턴");
        StartOfTurn(s);
        // Another player's move can leave the board to me alone.
        CheckAll(s); if (s.Winner is not null) return;
        // The first player's 3·6·9th turn opens a draft for everyone who has not had that one yet.
        var round = Array.IndexOf(Milestones, p.Turn) + 1;
        if (round > 0 && s.Active == (s.First ?? s.Active) && s.Players.Any(q => DraftsOf(q) < round)) StartDraft(s, round, rng); else AfterDraft(s);
    }
    private static void StartOfTurn(JeungYutState s)
    {
        var i = s.Active; var p = s.Players[i];
        foreach (var shot in s.Snipes.Where(x => x.Owner == i).ToList())
        {
            s.Snipes.Remove(shot); var hit = 0;
            for (var j = 0; j < s.Players.Count; j++)
            {
                var tokens = s.Players[j].Tokens.Where(t => Position(t) == shot.Node).ToList();
                if (tokens.Count > 0) hit += Bury(s, i, j, tokens);
            }
            Note(s, $"{p.Name}의 명사수! {SquareLabel(shot.Node)}: {(hit > 0 ? $"{hit}개 명중" : "빗나감")}");
        }
        if (s.Reaper?.Owner == i) MoveReaper(s);
        if (Has(s, i, "cult"))
        {
            var gain = p.Tokens.Count(OnBoard); p.Coins += gain;
            if (gain > 0) Note(s, $"{p.Name} · 의식 코인 +{gain} ({p.Coins}/12)");
        }
        if (p.FishBonus > 0)
        {
            for (var k = 0; k < p.FishBonus; k++) s.Pending.Add(new() { Id = s.NextId++, Value = 2 });
            Note(s, $"{p.Name} · 어부지리! 개 {p.FishBonus}개"); p.FishBonus = 0;
        }
        if (p.Domain is { } domain && p.Turn >= domain.Until)
        {
            var t = p.Tokens.FirstOrDefault(x => x.Id == domain.Token);
            if (t is not null && Position(t) == domain.Node) p.WinBy = "영역 전개 · 두 차례 생존"; else p.Domain = null;
        }
    }
    private static void MoveReaper(JeungYutState s)
    {
        var reaper = s.Reaper!; var owner = reaper.Owner; var start = reaper.Node;
        var targets = s.Players.SelectMany((q, j) => j == owner ? [] : q.Tokens.Select(Position)).Where(OnBoard).ToHashSet();
        if (targets.Count == 0) return;
        if (!targets.Contains(start))
        {
            // Breadth-first search remembers the first step of the shortest way to the nearest piece.
            var first = new Dictionary<string, string?> { [start] = null }; var queue = new Queue<string>([start]); string? step = null;
            while (queue.Count > 0 && step is null)
            {
                var node = queue.Dequeue();
                foreach (var next in Adjacent[node])
                {
                    if (first.ContainsKey(next)) continue;
                    first[next] = node == start ? next : first[node];
                    if (targets.Contains(next)) { step = first[next]; break; }
                    queue.Enqueue(next);
                }
            }
            if (step is null) return;
            reaper.Node = step;
        }
        var at = reaper.Node; var hit = 0;
        for (var j = 0; j < s.Players.Count; j++)
        {
            if (j == owner) continue;
            var tokens = s.Players[j].Tokens.Where(t => Position(t) == at).ToList();
            if (tokens.Count > 0) hit += Bury(s, owner, j, tokens);
        }
        Note(s, $"{s.Players[owner].Name}의 사신이 {SquareLabel(at)}(으)로 움직였습니다.{(hit > 0 ? $" 말 {hit}개가 쓰러졌습니다." : "")}");
    }
    private static void AfterDraft(JeungYutState s)
    {
        var p = s.Active;
        s.Phase = Has(s, p, "flick") && s.Players[p].Turn % 4 == 0 && s.Players[p].Tokens.Any(t => OnBoard(t) && !Group(s, p, t.Id).Any(x => Frozen(s.Players[p], x))) &&
            s.Players.Where((_, i) => i != p).Any(other => other.Tokens.Any(OnBoard)) ? FlickPhase : Roll;
    }
    private static void Win(JeungYutState s, int p, string reason)
    {
        s.Winner = p; s.WinReason = reason; s.Phase = Won; Note(s, $"{s.Players[p].Name} 승리! {reason}");
    }
    public static void CheckWin(JeungYutState s, int p)
    {
        var player = s.Players[p]; var tokens = player.Tokens;
        if (tokens.All(t => t.Done)) { Win(s, p, $"말 {tokens.Count}개 모두 완주"); return; }
        if (player.WinBy is { } by) { Win(s, p, by); return; }
        if (Has(s, p, "score") && new[] { -1, 1, 2, 3, 4, 5 }.All(player.Thrown.Contains)) { Win(s, p, "악보 완성 · 빽도부터 모까지"); return; }
        if (Has(s, p, "lonely") && Enumerable.Range(0, s.Players.Count).All(i => i == p || player.CaughtBy.Contains(i))) { Win(s, p, "나만 친구 없어 · 모두에게 잡힘"); return; }
        if (Has(s, p, "cult") && player.Coins >= 12) { Win(s, p, "마신 소환 · 의식 코인 12개"); return; }
        if (Has(s, p, "coup") && player.CoupKills >= 4) { Win(s, p, "무신정변 · 상대 말 4개 처치"); return; }
        if (Has(s, p, "garlic") && player.Garlic is { Count: 0 }) { Win(s, p, "웅녀 · 마늘 4개 모으기"); return; }
        if (Has(s, p, "kim") && player.KimDoneTurn is int kimDone && kimDone <= player.KimUntil) { Win(s, p, "김첨지 · 6턴 안에 완주"); return; }
        var board = s.Players.SelectMany((x, i) => x.Tokens.Where(OnBoard).Select(t => (I: i, Node: Position(t)))).ToList();
        if (Has(s, p, "alone") && board.Count > 1 && board.All(x => x.I == p && x.Node == board[0].Node)) { Win(s, p, "천상천하 유아독존"); return; }
        // Four of my pieces, however many I hold (짐덩이와 복덩이 has a fifth that may be anywhere).
        var pos = tokens.Select(Position).Where(OnBoard).ToList();
        if (Has(s, p, "tower") && pos.GroupBy(x => x).Any(x => x.Count() >= 4)) { Win(s, p, "사단 합체 · 말 4개 업기"); return; }
        if (Has(s, p, "line") && Lines.Any(l => Enumerable.Range(0, Math.Max(0, l.Length - 3)).Any(i => l.Skip(i).Take(4).All(node => pos.Count(x => x == node) == 1))))
            Win(s, p, "일렬횡대 · 연속 4칸");
    }
    private static bool Jinxed(JeungYutPlayer p) => p.JinxUntil >= p.Turn && p.Turn > 0;
    private static int RolledValue(JeungYutState s, Func<double> rng)
    {
        var p = s.Players[s.Active];
        if (Has(s, s.Active, "moordo")) return rng() < .25 ? (Jinxed(p) ? 3 : 5) : 1;
        if (Has(s, s.Active, "banchan"))
        {
            double draw = rng(), moChance = .33 / 16;
            if (draw < moChance) return Jinxed(p) ? 3 : 5;
            var ordinary = (draw - moChance) / (1 - moChance);
            return ordinary < 4.0 / 14 ? 1 : ordinary < 10.0 / 14 ? 2 : 3;
        }
        var sticks = p.Sticks ?? 4;
        var bits = (int)Math.Floor(rng() * (1 << sticks)); var count = System.Numerics.BitOperations.PopCount((uint)bits);
        var value = sticks == 6 ? (count == 0 ? 5 : count == 6 ? 0 : Math.Min(count, 4)) : count == 0 || count == 5 ? 5 : count;
        if (s.Backdo && bits == 1) value = -1;
        if (value == -1 && Has(s, s.Active, "forward")) value = 1;
        return Jinxed(p) && value >= 4 ? 3 : value;
    }
    private static int ExtraThrows(JeungYutState s, int value) => value == 5 && Has(s, s.Active, "banchan") ? 2 : value >= 4 ? 1 : 0;

    public static JeungYutToken Walk(JeungYutToken token, int steps, string route = "outer")
    {
        var t = CloneToken(token);
        if (steps < 0)
        {
            if (t.Path.Count == 0) return t;
            var from = t.Path[^1];
            t.Path.RemoveAt(t.Path.Count - 1);
            // Backing off the first square stops on the start square, which is also the finish; a piece on the board never returns to reserve.
            if (t.Path.Count == 0) t.Path.Add(Back.TryGetValue(from, out var back) ? back : "o" + (int.Parse(from[1..]) + 19) % 20);
            return t;
        }
        for (var i = 0; i < steps && !t.Done; i++)
        {
            var here = Position(t); string next;
            if (here == Home) next = "o1";
            else if (here == "o0") { t.Done = true; continue; }
            else if (i == 0 && route == "shortcut" && here is "o5" or "o10") next = here == "o5" ? "a1" : "b1";
            // A shortcut stays straight when passing the center; stopping there allows the short exit next turn.
            else if (here == "c") next = i == 0 ? (route == "long" ? "a4" : "b4") : (t.Path.Count >= 2 && t.Path[^2] == "a2" ? "a4" : "b4");
            else next = Next.TryGetValue(here, out var n) ? n : "o" + (int.Parse(here[1..]) + 1) % 20;
            t.Path.Add(next);
        }
        return t;
    }
    private static JeungYutToken CloneToken(JeungYutToken t) => new()
    {
        Id = t.Id, Path = [.. t.Path], Done = t.Done, Returning = t.Returning, Shielded = t.Shielded, Soul = t.Soul, FrozenUntil = t.FrozenUntil,
    };
    private static List<JeungYutToken> Group(JeungYutState s, int p, int id)
    {
        var t = s.Players[p].Tokens.FirstOrDefault(t => t.Id == id);
        if (t is null || t.Done) return [];
        var pos = Position(t);
        return pos == Home ? [t] : [.. s.Players[p].Tokens.Where(x => Position(x) == pos)];
    }
    private static bool VanguardOn(JeungYutPlayer p) => p.Vanguard is int v && p.Augments.Contains("vanguard") && p.Tokens.Any(t => t.Id == v && OnBoard(t));
    private static bool Frozen(JeungYutPlayer p, JeungYutToken t) => (t.FrozenUntil > 0 && t.FrozenUntil >= p.Turn) || p.Domain?.Token == t.Id;
    public static bool IsFrozen(JeungYutPlayer p, JeungYutToken t) => Frozen(p, t);
    private static bool Peaceful(JeungYutState s, int a, int b) => a != b && (Has(s, a, "peace") || Has(s, b, "peace"));
    private static bool PeaceBlocks(JeungYutState s, int i, string node)
    {
        if (!OnBoard(node)) return false;
        var j = s.Players.FindIndex(q => q != s.Players[i] && q.Tokens.Any(t => Position(t) == node));
        return j >= 0 && Peaceful(s, i, j);
    }
    private static int Distance(JeungYutState s, JeungYutResult result, List<JeungYutToken> g)
    {
        if (result.Value < 0) return -1;
        var p = s.Players[s.Active]; var n = result.Value;
        if (Has(s, s.Active, "stride") && p.Turn % 3 == 0 && !p.StrideUsed) n++;
        if (Has(s, s.Active, "solo") && g.Count == 1 && n > 0 && result.Value == 1) n++;
        if (Has(s, s.Active, "comeback") && Position(g[0]) == Home && g[0].Returning) n += 2;
        if (DopamineTurnsLeft(p) > 0) n++;
        else if (DopamineDebuffTurnsLeft(p) > 0) n--;
        if (result.Value > 0 && VanguardOn(p)) n++;
        if (result.Value > 0 && p.LastDanceTurn == p.Turn) n *= 2;
        if (Has(s, s.Active, "heavy") && g.Count > 1 && n > 1) n--;
        return Math.Max(0, n + p.Boost);
    }
    public static List<JeungYutMove> LegalMoves(JeungYutState s)
    {
        if (s.Phase is not (Roll or Move)) return [];
        var p = s.Active; var moves = new List<JeungYutMove>(); var seen = new HashSet<string>();
        foreach (var t in s.Players[p].Tokens)
        {
            var pos = Position(t);
            if (t.Done || seen.Contains(pos)) continue;
            if (pos != Home) seen.Add(pos);
            var g = Group(s, p, t.Id);
            if (g.Any(x => Frozen(s.Players[p], x))) continue;
            foreach (var result in s.Pending)
            {
                if (result.Value < 0 && pos == Home) continue;
                var steps = Distance(s, result, g);
                string[] routes = steps <= 0 ? ["outer"] : pos is "o5" or "o10" ? ["outer", "shortcut"] : pos == "c" ? ["short", "long"] : ["outer"];
                foreach (var route in routes)
                {
                    var moved = Walk(t, steps, route);
                    if (PeaceBlocks(s, p, Position(moved))) continue;
                    moves.Add(new(t.Id, result.Id, route, steps, Position(moved), g.Count, moved.Path));
                }
            }
        }
        return moves;
    }
    public static List<JeungYutRecruit> RecruitOptions(JeungYutState s)
    {
        var p = s.Players[s.Active];
        if (s.Winner is not null || s.Phase is not (Roll or Move or FlickPhase) || !Has(s, s.Active, "recruit") || p.RecruitUsed || p.Tokens.Count(t => t.Done) != 2) return [];
        var reserves = p.Tokens.Where(t => Position(t) == Home).ToList(); var runners = p.Tokens.Where(OnBoard).ToList();
        return [.. reserves.SelectMany(reserve => runners.Select(target => new JeungYutRecruit(reserve.Id, target.Id)))];
    }
    // Who stands on node, leaving out the pieces in `moving` (an attacker that is about to leave its square).
    private static int Occupant(JeungYutState s, string node, ICollection<JeungYutToken>? moving = null) =>
        s.Players.FindIndex(p => p.Tokens.Any(t => Position(t) == node && (moving is null || !moving.Contains(t))));
    private static int Finished(JeungYutPlayer p) => p.Tokens.Count(t => t.Done);
    private static bool MyTurnPhase(JeungYutState s) => s.Winner is null && s.Phase is Roll or Move;
    public static List<string> TrapOptions(JeungYutState s)
    {
        var p = s.Players[s.Active];
        if (!MyTurnPhase(s) || !Has(s, s.Active, "trap") || p.Turn % 3 != 0 || p.TrapTurn == p.Turn) return [];
        return [.. p.Tokens.Select(Position).Distinct().Where(node => OnBoard(node) && !s.Traps.Any(trap => trap.Node == node))];
    }
    public static JeungYutCopy? CopyOption(JeungYutState s)
    {
        var p = s.Players[s.Active]; var from = PreviousSeat(s, s.Active); var previous = s.Players[from];
        if (!MyTurnPhase(s) || s.Throws <= 0 || !Has(s, s.Active, "copy") || p.Copies <= 0 || previous.LastValue is not int value) return null;
        return new(from, value);
    }
    public static bool SwapReady(JeungYutState s)
    {
        var p = s.Players[s.Active];
        return MyTurnPhase(s) && Has(s, s.Active, "swap") && !p.SwapUsed && s.Players.Where((_, i) => i != s.Active).Any(other => Finished(other) > Finished(p))
            && p.Tokens.Any(OnBoard) && s.Players.Where((_, i) => i != s.Active).Any(other => other.Tokens.Any(OnBoard));
    }
    public static List<JeungYutSwapTarget> SwapTargets(JeungYutState s, int? token)
    {
        var mine = s.Players[s.Active].Tokens.FirstOrDefault(t => t.Id == token);
        if (!SwapReady(s) || mine is null || !OnBoard(mine)) return [];
        var output = new List<JeungYutSwapTarget>();
        for (var owner = 0; owner < s.Players.Count; owner++)
        {
            if (owner == s.Active) continue;
            var other = s.Players[owner]; var seen = new HashSet<string>();
            foreach (var t in other.Tokens)
            {
                var node = Position(t);
                if (OnBoard(node) && seen.Add(node)) output.Add(new(owner, t.Id, node, other.Tokens.Count(x => Position(x) == node)));
            }
        }
        return output;
    }
    public static bool QuakeReady(JeungYutState s) =>
        MyTurnPhase(s) && Has(s, s.Active, "quake") && !s.Players[s.Active].QuakeUsed && s.Players.Any(p => p.Tokens.Any(OnBoard));
    private static int JinxTarget(JeungYutState s)
    {
        static int Progress(JeungYutPlayer p) => Finished(p) * 100 + p.Tokens.Sum(t => t.Path.Count);
        return Enumerable.Range(0, s.Players.Count).Where(i => i != s.Active).OrderByDescending(i => Progress(s.Players[i])).First();
    }
    private static void ApplyJinx(JeungYutState s, int target)
    {
        var victim = s.Players[target]; victim.JinxUntil = TurnNow(s, target) + 2;
        Note(s, $"{s.Players[s.Active].Name}의 징크스! {victim.Name}은 다음 3턴 동안 윷·모가 걸로 바뀝니다.");
    }
    private static void Shove(JeungYutState s, JeungYutToken moved)
    {
        var ahead = Position(Walk(moved, 1)); if (!OnBoard(ahead)) return;
        var victim = Occupant(s, ahead); if (victim < 0 || victim == s.Active) return;
        var tokens = s.Players[victim].Tokens.Where(t => Position(t) == ahead).ToList(); if (tokens[0].Path.Count < 3) return;
        // A held piece (잠깐! · 영역 전개) stays put.
        if (tokens.Any(t => Frozen(s.Players[victim], t))) return;
        var back = Walk(Walk(tokens[0], -1), -1); var at = Occupant(s, Position(back)); if (at != -1 && at != victim) return;
        foreach (var t in tokens) t.Path = [.. back.Path];
        Note(s, $"{s.Players[s.Active].Name}: “비켜 비켜!” {s.Players[victim].Name}의 말 {tokens.Count}개를 2칸 뒤로 밀었습니다.");
    }
    private static void GainAugment(JeungYutState s, string id, Func<double> rng)
    {
        var p = s.Players[s.Active];
        p.Augments.Add(id); if (id == "shield") p.Shields = 2;
        if (id == "dopamine") { p.DopamineStart = TurnNow(s, s.Active); p.DopamineRelief = 0; }
        if (id == "aunt") p.Immunity = 3;
        if (id == "recruit") p.RecruitUsed = false;
        if (id == "copy") p.Copies = 3;
        if (id == "insurance") p.Insurance = 2;
        StartAugment(s, id, rng);
    }
    private static List<string> FreeNodes(JeungYutState s) => [.. Nodes.Keys.Where(node => node != "o0" && !s.Traps.Any(x => x.Node == node))];
    private static void StartAugment(JeungYutState s, string id, Func<double> rng)
    {
        var p = s.Players[s.Active];
        if (UsesPerGame.TryGetValue(id, out var count)) p.Uses[id] = count;
        if (id == "excess") p.Sticks = 6;
        if (id == "vanguard")
        {
            var t = p.Tokens.Where(x => !x.Done).OrderByDescending(x => x.Path.Count).ThenBy(x => x.Id).FirstOrDefault();
            if (t is not null) { p.Vanguard = t.Id; Note(s, $"{p.Name}의 {t.Id + 1}번 말이 선봉장이 됐습니다."); }
        }
        if (id == "marathon")
        {
            var t = p.Tokens.LastOrDefault(x => Position(x) == Home);
            if (t is not null) { p.Marathon = t.Id; Note(s, $"{p.Name}의 {t.Id + 1}번 말이 마라토너가 됐습니다."); }
        }
        if (id == "redbutton")
        {
            var n = 0;
            for (var j = 0; j < s.Players.Count; j++)
            {
                var tokens = s.Players[j].Tokens.Where(t => Diagonal.Contains(Position(t))).ToList(); if (tokens.Count == 0) continue;
                if (j == s.Active) { Fall(s, j, tokens); n += tokens.Count; }
                else n += Bury(s, s.Active, j, tokens);
            }
            Note(s, $"{p.Name}: 크고 빨간 버튼을 눌렀습니다! 지름길의 말 {n}개가 쓰러졌습니다.");
        }
        if (id == "nme")
        {
            var others = Enumerable.Range(0, s.Players.Count).Where(j => j != s.Active).ToList(); var j = others[(int)Math.Floor(rng() * others.Count)];
            var n = Bury(s, s.Active, j, [.. s.Players[j].Tokens.Where(OnBoard)]);
            Note(s, $"{p.Name}: “나만 아니면 돼~” {s.Players[j].Name}의 말 {n}개가 쓰러졌습니다.");
        }
        if (id == "wait")
        {
            var runners = s.Players.SelectMany((q, j) => j == s.Active ? [] : q.Tokens.Where(OnBoard).Select(t => (J: j, T: t))).OrderByDescending(x => x.T.Path.Count).ToList();
            if (runners.Count > 0)
            {
                var (j, t) = runners[0]; var q = s.Players[j];
                foreach (var x in q.Tokens.Where(x => Position(x) == Position(t)).ToList()) x.FrozenUntil = TurnNow(s, j) + 1;
                Note(s, $"{p.Name}: “잠깐!” {q.Name}의 가장 앞선 말이 2턴 동안 묶였습니다.");
            }
        }
        if (id == "echo") { s.Echo = true; s.EchoRepeat = false; Note(s, "메아리의 형상! 이제부터 모두 차례를 두 번씩 합니다."); }
        if (id == "poop")
        {
            var nodes = Sample(FreeNodes(s), 3, rng); s.Traps.AddRange(nodes.Select(node => new JeungYutTrap { Node = node, Owner = s.Active, Kind = "poop" }));
            Note(s, $"{p.Name}: 히히 똥! 판에 똥 3개");
        }
        if (id == "reaper") { s.Reaper = new() { Node = "c", Owner = s.Active }; Note(s, $"{p.Name}이(가) 중앙에 사신을 불렀습니다."); }
        if (id == "chance")
        {
            // One at a time, so each pick rules out what it cannot be held with.
            var extra = new List<string>();
            for (var k = 0; k < 4; k++)
            {
                var more = Sample(AvailableAugments(s).Select(a => a.Id).Where(x => x is not ("jinx" or "objection" or "chance")), 1, rng);
                if (more.Count == 0) break;
                extra.Add(more[0]); GainAugment(s, more[0], rng);
            }
            Note(s, $"{p.Name}의 역전 찬스! {string.Join(" · ", extra.Select(x => AugmentOf(x).Name))}");
        }
        if (id == "piggy")
        {
            var reserves = p.Tokens.Where(t => Position(t) == Home).ToList();
            if (reserves.Count > 0 && !Capture(s, s.Active, "o1").Blocked)
            {
                foreach (var t in reserves) { t.Path = ["o1"]; t.Returning = false; }
                Note(s, $"{p.Name}: “이리 오너라 업고 놀자!” 말 {reserves.Count}개가 업고 도 칸에 섰습니다.");
            }
        }
        if (id == "garlic")
        {
            p.Garlic = Sample(FreeNodes(s).Where(node => !p.Tokens.Any(t => Position(t) == node)), 4, rng);
            Note(s, $"{p.Name}의 마늘 4개가 판에 흩어졌습니다.");
        }
        if (id == "kim")
        {
            var runner = p.Tokens.Where(t => !t.Done).OrderByDescending(t => t.Path.Count).ThenBy(t => t.Id).FirstOrDefault();
            if (runner is not null)
            {
                p.KimToken = runner.Id; p.KimUntil = TurnNow(s, s.Active) + 5;
                Note(s, $"{p.Name}의 {runner.Id + 1}번 말이 김첨지가 됐습니다. {p.KimUntil}번째 턴까지 완주하면 승리!");
            }
        }
        if (id == "party")
        {
            var nodes = Sample(FreeNodes(s), 10, rng);
            s.Traps.AddRange(nodes.Select((node, i) => new JeungYutTrap { Node = node, Owner = s.Active, Kind = i < 6 ? "party" : "reward" }));
            Note(s, $"{p.Name}: “말이오? 파티!” 함정 6개와 보상 4개가 깔렸습니다.");
        }
        if (id == "trade")
        {
            // The piece left behind is a waiting one when possible, never one another augment names; pieces are renumbered so their numbers
            // stay their places, and everything that names a piece follows it.
            int Keep(JeungYutToken t) => t.Id == p.KimToken || t.Id == p.Marathon || t.Id == p.Vanguard || t.Id == p.Domain?.Token || p.Bonfire?.Ids.Contains(t.Id) == true ? 1 : 0;
            var gone = p.Tokens.Where(t => !t.Done).OrderBy(Keep).ThenBy(t => Position(t) == Home ? 0 : 1).ThenBy(t => t.Path.Count).ThenByDescending(t => t.Id).FirstOrDefault();
            if (gone is not null)
            {
                p.Tokens.Remove(gone);
                var renumber = p.Tokens.Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i);
                int? Follow(int? id) => id is int old && renumber.TryGetValue(old, out var moved) ? moved : null;
                p.KimToken = Follow(p.KimToken); p.Marathon = Follow(p.Marathon); p.Vanguard = Follow(p.Vanguard);
                if (p.Domain is { } domain) { if (Follow(domain.Token) is int kept) domain.Token = kept; else p.Domain = null; }
                if (p.Bonfire is { } fire) { fire.Ids = [.. fire.Ids.Select(x => Follow(x)).OfType<int>()]; if (fire.Ids.Count == 0) p.Bonfire = null; }
                for (var i = 0; i < p.Tokens.Count; i++) p.Tokens[i].Id = i;
            }
            p.Sticks = 3; Note(s, $"{p.Name}: “등가교환!” 말 1개와 윷가락 1개를 내려놓았습니다.");
        }
        if (id == "bundle")
        {
            p.Tokens.Add(new() { Id = p.Tokens.Count }); p.Sticks = 5;
            Note(s, $"{p.Name}: 짐덩이와 복덩이! 말 1개와 윷가락 1개가 늘었습니다.");
        }
    }
    // Pieces killed by an augment rather than by landing on them; 평화 협정 and shields still apply.
    private static int Bury(JeungYutState s, int killer, int vi, List<JeungYutToken> tokens)
    {
        if (tokens.Count == 0 || Peaceful(s, killer, vi)) return 0;
        var victim = s.Players[vi]; var safe = tokens.Where(t => t.Shielded).ToList(); var dead = tokens.Where(t => !t.Shielded).ToList();
        foreach (var t in safe) t.Shielded = false;
        if (safe.Count > 0) Note(s, $"{victim.Name}의 보호막! 말 {safe.Count}개가 버텼습니다.");
        foreach (var t in dead) { t.Path = []; t.Done = false; t.Returning = true; }
        AfterDeath(s, killer, vi, dead, null, true);
        return dead.Count;
    }
    // My own pieces knocked down by my own doing (빨간 버튼 · 필살기 · 희생 · 성배 · 라스트 댄스 · 카니발리즘 · 알까기 빗나감): they still die like any other.
    private static void Fall(JeungYutState s, int vi, List<JeungYutToken> tokens)
    {
        foreach (var t in tokens) { t.Path = []; t.Done = false; t.Returning = true; }
        AfterDeath(s, vi, vi, tokens, null, false);
    }
    // Every death ends up here: a dead piece loses its soul, shield and hold, and comes back with 다시 출발.
    private static void AfterDeath(JeungYutState s, int killer, int vi, List<JeungYutToken> dead, string? avoid, bool revive, ICollection<JeungYutToken>? moving = null)
    {
        if (dead.Count == 0) return;
        var victim = s.Players[vi]; var k = s.Players[killer];
        foreach (var t in dead) { t.Soul = false; t.Shielded = false; t.FrozenUntil = 0; }
        if (killer != vi)
        {
            if (Has(s, killer, "coup")) k.CoupKills += dead.Count;
            if (Has(s, vi, "lonely") && !victim.CaughtBy.Contains(killer)) victim.CaughtBy.Add(killer);
            for (var j = 0; j < s.Players.Count; j++)
            {
                if (j == killer || j == vi || j == s.Active || !Has(s, j, "fisher")) continue;
                var q = s.Players[j]; q.FishCount += dead.Count;
                while (q.FishCount >= 2) { q.FishCount -= 2; q.FishBonus++; }
            }
        }
        if (victim.Domain is { } domain && dead.Any(t => t.Id == domain.Token)) { victim.Domain = null; Note(s, $"{victim.Name}의 영역 전개가 깨졌습니다."); }
        var fire = victim.Bonfire; var back = fire is null ? [] : dead.Where(t => fire.Ids.Contains(t.Id)).ToList();
        if (revive && back.Count > 0 && fire!.Node != avoid && Occupant(s, fire.Node, moving) is var at && (at == -1 || at == vi))
        {
            foreach (var t in back) { t.Path = [.. fire.Path]; t.Returning = false; }
            victim.Bonfire = null; Note(s, $"{victim.Name}의 화톳불! 말 {back.Count}개가 부활했습니다.");
        }
    }
    private static void Record(JeungYutState s, int value)
    {
        var p = s.Players[s.Active];
        if (value != 0) p.LastValue = value;
        if (!p.Thrown.Contains(value)) p.Thrown.Add(value);
        p.TurnValues.Add(value);
        if (Has(s, s.Active, "lucky7") && p.TurnValues.Count(v => v == value) >= 3) p.WinBy = "777 · 같은 결과 세 번";
        if (value == 2) p.GaeCount++;
        if (value == 3 && Has(s, s.Active, "jajinmori"))
        {
            p.GeolCount++;
            if (p.GeolCount % 2 == 0) { s.Pending.Add(new() { Id = s.NextId++, Value = 2 }); Note(s, $"{p.Name} · 자진모리 장단! 개 하나 더"); }
        }
    }
    // A thrown result counts toward records and may earn extra throws; a gifted one (개들을 풀어라 · 도베르만) does neither.
    private static int AddResult(JeungYutState s, int value, bool thrown)
    {
        var p = s.Players[s.Active];
        if (thrown) Record(s, value);
        if (value == 0) { Note(s, $"{p.Name} · 과유불급! 꽝"); return 0; }
        var extra = thrown ? ExtraThrows(s, value) : 0; s.Throws += extra;
        s.Pending.Add(new() { Id = s.NextId++, Value = value });
        return thrown && Poisoned(s, value) ? 0 : extra;
    }
    // 독이 든 성배: a 모 thrown (or thrown again) in the turn the cup was drunk knocks down every piece on the board and ends the turn.
    private static bool Poisoned(JeungYutState s, int value)
    {
        var p = s.Players[s.Active];
        if (value != 5 || p.ChaliceTurn != p.Turn) return false;
        var tokens = p.Tokens.Where(OnBoard).ToList(); Fall(s, s.Active, tokens);
        s.Pending = []; s.Throws = 0; Note(s, $"{p.Name} · 독이 든 성배! 모가 나와 판 위의 말 {tokens.Count}개가 쓰러졌습니다.");
        return true;
    }
    // 슬쩍!: one step up or down the ladder 빽도 · 도 · 개 · 걸 · 윷 · 모 (빽도 only in games that use it).
    private static List<int> Flips(JeungYutState s, int value)
    {
        int[] ladder = s.Backdo ? [-1, 1, 2, 3, 4, 5] : [1, 2, 3, 4, 5];
        var at = Array.IndexOf(ladder, value);
        return at < 0 ? [] : [.. new[] { at - 1, at + 1 }.Where(k => k >= 0 && k < ladder.Length).Select(k => ladder[k])];
    }
    private static List<(string Node, int Owner)> BadukVictims(JeungYutState s)
    {
        var i = s.Active; var mine = s.Players[i].Tokens.Where(OnBoard).Select(Position).ToHashSet();
        var order = new List<string>(); var owners = new Dictionary<string, int>();
        foreach (var line in Lines)
        {
            var marks = Enumerable.Range(0, line.Length).Where(k => mine.Contains(line[k])).ToList();
            for (var a = 0; a + 1 < marks.Count; a++)
                for (var k = marks[a] + 1; k < marks[a + 1]; k++)
                    for (var j = 0; j < s.Players.Count; j++)
                        if (j != i && s.Players[j].Tokens.Any(t => Position(t) == line[k]))
                        {
                            if (!owners.ContainsKey(line[k])) order.Add(line[k]);
                            owners[line[k]] = j;
                        }
        }
        return [.. order.Select(node => (node, owners[node]))];
    }
    private static JeungYutToken TruckEnd(JeungYutState s, JeungYutToken token)
    {
        var t = CloneToken(token);
        for (var i = 0; i < 20 && Position(t) != "o0"; i++)
        {
            var next = Walk(t, 1);
            if (next.Done || Occupant(s, Position(next)) != -1) break;
            t = next;
        }
        return t;
    }
    // Every augment skill a player can use right now; the page shows these as buttons and Act accepts only these.
    public static List<JeungYutSkill> SkillActions(JeungYutState s, int? token)
    {
        var i = s.Active; var p = s.Players[i]; var output = new List<JeungYutSkill>();
        if (!MyTurnPhase(s)) return output;
        void Add(string id, string label, JeungYutAction? action) => output.Add(new(id, label, action));
        if (Has(s, i, "dogs") && Uses(p, "dogs") > 0) Add("dogs", $"개 얻기 ({Uses(p, "dogs")}회 남음)", new() { Type = "dogs" });
        if (Has(s, i, "loan") && Uses(p, "loan") > 0) Add("loan", $"던지기 +1 · 다음 차례 쉼 ({Uses(p, "loan")}회 남음)", new() { Type = "loan" });
        if (Has(s, i, "doberman") && Uses(p, "doberman") > 0 && p.GaeCount > 0) Add("doberman", $"모 {Math.Min(3, p.GaeCount)}개 얻기", new() { Type = "doberman" });
        if (Has(s, i, "chalice") && p.ChaliceTurn != p.Turn) Add("chalice", "성배 마시기 · 던지기 +3", new() { Type = "chalice" });
        if (Has(s, i, "lastdance") && Uses(p, "lastdance") > 0) Add("lastdance", "춤추기 · 던지기 +2, 이동 2배", new() { Type = "lastdance" });
        if (s.Throws > 0)
        {
            if (Has(s, i, "hand") && Uses(p, "hand") > 0)
                foreach (var value in s.Backdo ? new[] { -1, 1, 2, 3, 4, 5 } : [1, 2, 3, 4, 5]) Add("hand", $"{Label(value)} 내기", new() { Type = "hand", Value = value });
            if (Has(s, i, "loner") && Uses(p, "loner") > 0) Add("loner", $"걸 내기 ({Uses(p, "loner")}회 남음)", new() { Type = "loner" });
            if (Has(s, i, "sniper"))
                foreach (var node in s.Players.SelectMany((q, j) => j == i ? [] : q.Tokens.Where(OnBoard).Select(Position)).Distinct())
                    Add("sniper", $"{SquareLabel(node)} 조준", new() { Type = "snipe", Node = node });
        }
        if (Has(s, i, "sneak") && Uses(p, "sneak") > 0)
            foreach (var r in s.Pending) foreach (var value in Flips(s, r.Value)) Add("sneak", $"{Label(r.Value)} → {Label(value)}", new() { Type = "sneak", Result = r.Id, Value = value });
        if (Has(s, i, "baduk") && Uses(p, "baduk") > 0 && BadukVictims(s).Count > 0) Add("baduk", $"바둑 두기 · {BadukVictims(s).Count}곳 포위", new() { Type = "baduk" });
        if (Has(s, i, "throwhit") && Uses(p, "throwhit") > 0)
            for (var j = 0; j < s.Players.Count; j++) if (j != i) Add("throwhit", $"{s.Players[j].Name} 맞히기", new() { Type = "throwhit", Target = j });
        var sel = token is int id ? p.Tokens.FirstOrDefault(t => t.Id == id) : null;
        var g = sel is not null && OnBoard(sel) ? Group(s, i, sel.Id) : null;
        var held = g is not null && g.Any(t => Frozen(p, t));
        foreach (var skill in new[] { "timetravel", "assassin", "heaven", "bonfire", "sacrifice", "truck", "combo", "domain" })
        {
            if (!Has(s, i, skill) || Uses(p, skill) <= 0 || !p.Tokens.Any(OnBoard)) continue;
            if (g is null) { Add(skill, "판 위의 내 말을 먼저 고르세요.", null); continue; }
            var at = SquareLabel(Position(sel!)); var t = sel!.Id;
            // A held group (잠깐! · 영역 전개) cannot be carried off by 시간 여행 or 8톤 트럭.
            if (skill == "timetravel" && !held)
                for (var n = 1; n <= Math.Min(3, sel.Path.Count - 1); n++) Add(skill, $"{at}에서 {n}칸 되돌리기", new() { Type = "timetravel", Token = t, Steps = n });
            if (skill == "assassin") Add(skill, $"{at} 말에 영혼 넣기", new() { Type = "assassin", Token = t });
            if (skill == "heaven") Add(skill, $"{at} 말에 보호막", new() { Type = "heaven", Token = t });
            if (skill == "bonfire") Add(skill, $"{at}에 화톳불 놓기", new() { Type = "bonfire", Token = t });
            if (skill == "sacrifice") Add(skill, $"{t + 1}번 말 희생하기", new() { Type = "sacrifice", Token = t });
            if (skill == "truck" && !held && g.Count > 1 && Position(TruckEnd(s, sel)) != Position(sel))
                Add(skill, $"{at}에서 트럭 출발 → {SquareLabel(Position(TruckEnd(s, sel)))}", new() { Type = "truck", Token = t });
            if (skill == "combo" && g.Count > 2) Add(skill, $"{at} 묶음으로 필살기!", new() { Type = "combo", Token = t });
            if (skill == "domain") Add(skill, $"{t + 1}번 말로 영역 전개", new() { Type = "domain", Token = t });
        }
        return output;
    }
    // Every field the offered action names must match the request.
    private static bool SameAction(JeungYutAction offer, JeungYutAction action) =>
        offer.Type == action.Type && (offer.Value is null || offer.Value == action.Value) && (offer.Result is null || offer.Result == action.Result) &&
        (offer.Token is null || offer.Token == action.Token) && (offer.Target is null || offer.Target == action.Target) &&
        (offer.Node is null || offer.Node == action.Node) && (offer.Steps is null || offer.Steps == action.Steps);
    private static void UseSkill(JeungYutState s, JeungYutAction action, Func<double> rng)
    {
        if (!SkillActions(s, action.Token).Any(o => o.Action is { } offer && SameAction(offer, action))) throw new ArgumentException("지금은 쓸 수 없는 기술입니다.");
        var i = s.Active; var p = s.Players[i];
        void Spend(string id) => p.Uses[id] = Uses(p, id) - 1;
        var sel = action.Token is int id ? p.Tokens.FirstOrDefault(t => t.Id == id) : null;
        var g = sel is not null ? Group(s, i, sel.Id) : [];
        switch (action.Type)
        {
            case "dogs": Spend("dogs"); AddResult(s, 2, false); Note(s, $"{p.Name} · 개들을 풀어라! 개 하나"); break;
            case "loan": Spend("loan"); s.Throws++; p.Skip++; Note(s, $"{p.Name} · 대출! 던지기 +1, 다음 차례는 쉽니다."); break;
            case "doberman":
            {
                Spend("doberman"); var n = Math.Min(3, p.GaeCount);
                for (var k = 0; k < n; k++) AddResult(s, 5, false);
                Note(s, $"{p.Name} · 도베르만! 모 {n}개"); break;
            }
            case "chalice": p.ChaliceTurn = p.Turn; s.Throws += 3; Note(s, $"{p.Name} · 독이 든 성배를 마셨습니다. 던지기 +3, 이번 차례에 모가 나오면…"); break;
            case "lastdance": Spend("lastdance"); p.LastDanceTurn = p.Turn; s.Throws += 2; Note(s, $"{p.Name} · 라스트 댄스! 던지기 +2, 이번 턴 이동 2배"); break;
            case "hand":
            case "loner":
            {
                Spend(action.Type); var value = action.Type == "hand" ? action.Value!.Value : 3; s.Throws--;
                var extra = AddResult(s, value, true); s.LastRoll = new() { Id = s.Revision + 1, Owner = i, Value = value, Extra = extra };
                Note(s, $"{p.Name} · {(action.Type == "hand" ? "손은 눈보다 빠르다" : "외톨이")}! {Label(value)}{(extra > 0 ? " · 한 번 더" : "")}"); break;
            }
            case "snipe":
                s.Throws--; s.Snipes.Add(new() { Node = action.Node!, Owner = i });
                Note(s, $"{p.Name} · 명사수가 {SquareLabel(action.Node!)}을(를) 조준했습니다."); break;
            case "sneak":
            {
                Spend("sneak"); var r = s.Pending.First(x => x.Id == action.Result);
                Note(s, $"{p.Name} · 슬쩍! {Label(r.Value)} → {Label(action.Value!.Value)}"); r.Value = action.Value!.Value; break;
            }
            case "baduk":
            {
                Spend("baduk"); var killed = 0;
                foreach (var (node, owner) in BadukVictims(s)) killed += Bury(s, i, owner, [.. s.Players[owner].Tokens.Where(t => Position(t) == node)]);
                var gain = Math.Min(3, killed); s.Throws += gain; Note(s, $"{p.Name} · 바둑! 말 {killed}개를 잡고 던지기 +{gain}"); break;
            }
            case "throwhit":
            {
                Spend("throwhit"); var q = s.Players[action.Target!.Value]; q.Skip += 2;
                Note(s, $"{p.Name}의 윷이 {q.Name}에게 명중! 차례를 두 번 쉽니다."); break;
            }
            case "timetravel":
            {
                Spend("timetravel"); var path = g[0].Path.Take(g[0].Path.Count - action.Steps!.Value).ToList(); var outcome = Capture(s, i, path[^1], g);
                if (!outcome.Blocked) foreach (var t in g) t.Path = [.. path];
                Note(s, $"{p.Name} · 시간 여행! {action.Steps}칸 전으로"); break;
            }
            case "assassin": Spend("assassin"); foreach (var t in g) t.Soul = true; Note(s, $"{p.Name} · 암살자의 영혼을 깃들였습니다."); break;
            case "heaven": Spend("heaven"); foreach (var t in g) t.Shielded = true; Note(s, $"{p.Name} · 천상의 보호막!"); break;
            case "bonfire":
                Spend("bonfire"); p.Bonfire = new() { Node = Position(sel!), Path = [.. sel!.Path], Ids = [.. g.Select(t => t.Id)] };
                Note(s, $"{p.Name} · {SquareLabel(Position(sel))}에 화톳불을 피웠습니다."); break;
            case "sacrifice":
                Spend("sacrifice"); Fall(s, i, [sel!]);
                foreach (var t in p.Tokens) if (OnBoard(t)) t.Shielded = true;
                Note(s, $"{p.Name} · 희생! 남은 말들에 보호막이 생겼습니다."); break;
            case "truck":
            {
                Spend("truck"); var end = TruckEnd(s, sel!);
                foreach (var t in g) t.Path = [.. end.Path];
                Note(s, $"{p.Name} · 8톤 트럭 돌진! {SquareLabel(Position(end))}까지. 턴 종료"); s.Pending = []; s.Throws = 0; break;
            }
            case "combo":
            {
                Spend("combo"); var killed = 0;
                for (var j = 0; j < s.Players.Count; j++)
                {
                    var tokens = s.Players[j].Tokens.Where(t => OnBoard(t) && !g.Contains(t)).ToList(); if (tokens.Count == 0) continue;
                    if (j == i) { Fall(s, i, tokens); killed += tokens.Count; }
                    else killed += Bury(s, i, j, tokens);
                }
                Note(s, $"{p.Name} · 3단 합체 필살기!!! 말 {killed}개가 날아갔습니다. 턴 종료"); s.Pending = []; s.Throws = 0; break;
            }
            case "domain":
                Spend("domain"); p.Domain = new() { Token = sel!.Id, Node = Position(sel), Until = p.Turn + 2 };
                Note(s, $"{p.Name} · 영역 전개! {sel.Id + 1}번 말이 {p.Domain.Until}번째 턴 시작까지 버티면 승리"); break;
        }
        CheckAll(s); Settle(s, rng);
    }
    private static void CheckAll(JeungYutState s)
    {
        foreach (var i in new[] { s.Active }.Concat(Enumerable.Range(0, s.Players.Count).Where(i => i != s.Active)))
            if (s.Winner is null) CheckWin(s, i);
    }
    private static void Settle(JeungYutState s, Func<double> rng)
    {
        if (s.Winner is not null) return;
        if (s.Throws > 0) { s.Phase = Roll; return; }
        s.Phase = Move;
        if (LegalMoves(s).Count > 0) return;
        if (s.Pending.Count > 0) Note(s, "움직일 말이 없어 빽도를 소모합니다.");
        EndTurn(s, rng);
    }
    private static void EndTurn(JeungYutState s, Func<double> rng)
    {
        var p = s.Players[s.Active];
        if (p.LastDanceTurn == p.Turn)
        {
            var tokens = p.Tokens.Where(OnBoard).ToList(); Fall(s, s.Active, tokens);
            p.LastDanceTurn = -1; Note(s, $"{p.Name}의 라스트 댄스가 끝났습니다. 판 위의 말 {tokens.Count}개가 대기로 돌아갑니다.");
        }
        s.Pending = [];
        // 메아리의 형상: each player plays twice in a row.
        var repeat = s.Echo && !s.EchoRepeat; s.EchoRepeat = repeat;
        if (!repeat) s.Active = NextSeat(s, s.Active);
        s.Round++; BeginTurn(s, rng);
    }
    // `moving` is the attacking group, still on its own square: it does not block a retreat, a revival or an insurance restart.
    private static (int Caught, bool Blocked, List<int> Ids, string? Blocker) Capture(JeungYutState s, int owner, string at, ICollection<JeungYutToken>? moving = null, bool flick = false)
    {
        var vi = s.Players.FindIndex(p => p != s.Players[owner] && p.Tokens.Any(t => Position(t) == at));
        if (vi < 0) return (0, false, [], null);
        var victim = s.Players[vi]; var caught = victim.Tokens.Where(t => Position(t) == at).ToList();
        if (Peaceful(s, owner, vi)) { Note(s, $"평화 협정! {victim.Name}의 말은 잡을 수 없습니다."); return (0, true, [], "peace"); }
        if (!flick && caught.Count > 1 && victim.Augments.Contains("heavy")) { Note(s, $"{victim.Name}의 무거운 짐! 업은 묶음은 잡히지 않습니다."); return (0, true, [], "heavy"); }
        if (victim.Immunity > 0) { victim.Immunity--; Note(s, $"{victim.Name}: “어쩌라고!” 잡힘 면역 ({victim.Immunity}/3회 남음)"); return (0, true, [], "aunt"); }
        if (victim.Shields > 0) { victim.Shields--; Note(s, $"{victim.Name}의 호신부가 잡기를 막았습니다. ({victim.Shields}회 남음)"); return (0, true, [], "shield"); }
        if (caught.Any(t => t.Shielded)) { foreach (var t in caught) t.Shielded = false; Note(s, $"{victim.Name}의 보호막이 잡기를 막았습니다."); return (0, true, [], "heaven"); }
        var dead = caught;
        if (victim.Augments.Contains("friend") && caught.Count > 1)
        {
            var rest = caught.Skip(1).ToList(); var back = Walk(rest[0], -1); var there = Occupant(s, Position(back), moving);
            if (there == -1 || there == vi)
            {
                dead = [caught[0]];
                foreach (var t in rest) t.Path = [.. back.Path];
                Note(s, $"{victim.Name}의 프렌드 실드! 말 {rest.Count}개가 1칸 물러나 살아남았습니다.");
            }
        }
        var o3 = Occupant(s, "o3", moving);
        var insured = victim.Augments.Contains("insurance") && victim.Insurance > 0 && at != "o3" && (o3 == -1 || o3 == vi);
        foreach (var t in dead) { t.Path = insured ? ["o1", "o2", "o3"] : []; t.Done = false; t.Returning = !insured; }
        Note(s, $"{s.Players[owner].Name}, {victim.Name}의 말 {dead.Count}개 잡기!");
        AfterDeath(s, owner, vi, dead, at, !insured, moving);
        if (insured) { victim.Insurance--; Note(s, $"{victim.Name}의 실손보험! 잡힌 말이 3번 칸에서 다시 출발합니다. ({victim.Insurance}회 남음)"); }
        RelieveDopamine(s, owner, "상대 잡기");
        if (Has(s, owner, "hunter")) s.Players[owner].Boost = Math.Min(2, s.Players[owner].Boost + 1);
        if (owner == s.Active && Has(s, owner, "treason") && Finished(victim) > Finished(s.Players[owner]))
        {
            s.Throws++; Note(s, $"{s.Players[owner].Name}의 역모! 한 번 더 던집니다.");
        }
        return (dead.Count, false, [.. dead.Select(t => t.Id)], null);
    }

    // Pulling back launches the other way; a longer pull travels further, up to a cap the client cannot exceed.
    public static (double Dx, double Dy, double Power, double Length) FlickFromPull(double pullX, double pullY)
    {
        var length = Math.Sqrt(pullX * pullX + pullY * pullY);
        if (!double.IsFinite(pullX) || !double.IsFinite(pullY) || !double.IsFinite(length)) throw new ArgumentException("잘못된 알까기 드래그입니다.");
        var power = Math.Min(1, length / FlickMaxPull) * FlickMaxTravel;
        return (pullX != 0 ? -pullX / length : 0, pullY != 0 ? -pullY / length : 0, power, length);
    }
    // The disc travels in a straight line and stops at the first opponent stack within its radius.
    public static ((double X, double Y) To, string? Hit) SimulateFlick((double X, double Y) source, double dx, double dy, double power,
        IEnumerable<(double X, double Y, string Node)> targets)
    {
        var mag = Math.Sqrt(dx * dx + dy * dy);
        if (mag < .001) return (source, null);
        double travel = Math.Clamp(power, 0, FlickMaxTravel), ux = dx / mag, uy = dy / mag, best = travel;
        string? hit = null;
        foreach (var target in targets)
        {
            double tx = target.X - source.X, ty = target.Y - source.Y, along = tx * ux + ty * uy, perp2 = tx * tx + ty * ty - along * along;
            if (perp2 > 42 * 42 || along < 0) continue;
            var near = Math.Max(0, along - Math.Sqrt(42 * 42 - perp2));
            if (near <= best) { best = near; hit = target.Node; }
        }
        return ((source.X + ux * best, source.Y + uy * best), hit);
    }

    public static void Act(JeungYutState s, JeungYutAction action, Func<double> rng)
    {
        if (s.Phase == Won) throw new ArgumentException("이미 끝난 게임입니다.");
        if (s.Phase == DraftPhase) { DraftAct(s, action, rng); return; }
        var p = s.Players[s.Active];
        switch (action.Type)
        {
            case "augment":
            {
                if (s.Phase != Augment || action.Id is null || !s.Offers.Contains(action.Id)) throw new ArgumentException("선택할 수 없는 증강입니다.");
                s.Offers = [];
                if (action.Id == "objection") { Note(s, $"{p.Name} · 이의있음! 증강을 다시 고릅니다."); Draft(s, rng); break; }
                p.Drafts = DraftsOf(p) + 1;
                GainAugment(s, action.Id, rng);
                Note(s, $"{p.Name}의 증강: {AugmentOf(action.Id).Name}");
                CheckAll(s); if (s.Winner is not null) break;
                if (action.Id == "jinx" && s.Players.Count > 2) { s.Phase = JinxPhase; break; }
                if (action.Id == "jinx") ApplyJinx(s, 1 - s.Active);
                AfterDraft(s); break;
            }
            case "jinx":
            {
                if (s.Phase != JinxPhase || action.Target is not int target || target == s.Active || target < 0 || target >= s.Players.Count)
                    throw new ArgumentException("징크스를 걸 상대를 고르세요.");
                ApplyJinx(s, target); AfterDraft(s); break;
            }
            case "trap":
            {
                if (action.Node is null || !TrapOptions(s).Contains(action.Node)) throw new ArgumentException("지금은 이 칸에 덫을 놓을 수 없습니다.");
                s.Traps.Add(new() { Node = action.Node, Owner = s.Active });
                var mine = s.Traps.Where(trap => trap.Owner == s.Active && trap.Kind is null).ToList();
                if (mine.Count > 2) s.Traps.Remove(mine[0]);
                p.TrapTurn = p.Turn; Note(s, $"{p.Name} · 밤길 조심해! 덫을 놓았습니다."); break;
            }
            case "copy":
            {
                var copy = CopyOption(s) ?? throw new ArgumentException("따라 할 결과가 없습니다.");
                var value = copy.Value == -1 && Has(s, s.Active, "forward") ? 1 : copy.Value;
                p.Copies--; s.Throws--; p.LastValue = value;
                s.LastRoll = new() { Id = s.Revision + 1, Owner = s.Active, Value = value };
                s.Pending.Add(new() { Id = s.NextId++, Value = value });
                Note(s, $"{p.Name} · 따라쟁이! {s.Players[copy.From].Name}의 {Label(value)} ({p.Copies}회 남음)"); Settle(s, rng); break;
            }
            case "swap":
            {
                var target = SwapTargets(s, action.Token).FirstOrDefault(x => x.Owner == action.Owner && x.Token == action.Target)
                    ?? throw new ArgumentException("바꿀 수 있는 말이 아닙니다.");
                var mine = Group(s, s.Active, action.Token!.Value); var theirs = Group(s, target.Owner, target.Token);
                List<string> myPath = [.. mine[0].Path], theirPath = [.. theirs[0].Path];
                foreach (var t in mine) { t.Path = [.. theirPath]; t.Returning = false; }
                foreach (var t in theirs) { t.Path = [.. myPath]; t.Returning = false; }
                p.SwapUsed = true; Note(s, $"{p.Name}: “자리 바꿔줘!” {s.Players[target.Owner].Name}의 말과 자리를 바꿨습니다. 턴 종료!");
                s.Pending = []; s.Throws = 0; CheckAll(s); Settle(s, rng); break;
            }
            case "quake":
            {
                if (!QuakeReady(s)) throw new ArgumentException("지진은 판당 한 번, 내 차례에만 쓸 수 있습니다.");
                // Every group is chosen before any moves, so a group stepping onto its own team's square is not pushed twice.
                var groups = s.Players.SelectMany((owner, i) => owner.Tokens.Select(Position).Distinct().Where(OnBoard).Select(node =>
                {
                    var tokens = owner.Tokens.Where(t => Position(t) == node).ToList();
                    return (I: i, Tokens: tokens, Back: Walk(tokens[0], -1));
                })).ToList();
                foreach (var (i, tokens, back) in groups)
                {
                    var at = Occupant(s, Position(back)); if (at != -1 && at != i) continue;
                    foreach (var t in tokens) t.Path = [.. back.Path];
                }
                p.QuakeUsed = true; Note(s, $"{p.Name}: “지진났다!” 판 위의 모든 말이 1칸 뒤로 밀렸습니다.");
                CheckAll(s); if (s.Winner is null) Settle(s, rng); break;
            }
            case "draftReroll":
            {
                if (s.Phase != Augment || p.DraftRerolls <= 0) throw new ArgumentException("증강 재선택을 사용할 수 없습니다.");
                var previous = s.Offers.ToList(); p.DraftRerolls--;
                s.Offers = Sample(AvailableAugments(s).Where(a => !previous.Contains(a.Id)).Select(a => a.Id), 3, rng);
                break;
            }
            case "roll":
            {
                if (s.Phase is not (Roll or Move) || s.Throws <= 0) throw new ArgumentException("던질 수 없는 차례입니다.");
                int value;
                if (Has(s, s.Active, "choice"))
                {
                    if (action.Value is not (1 or 2)) throw new ArgumentException("도 또는 개를 고르세요.");
                    value = action.Value.Value;
                }
                else value = RolledValue(s, rng);
                var dual = Has(s, s.Active, "dual"); if (dual && value == 5) value = 1;
                s.Throws--; var extra = AddResult(s, value, true); int? second = null;
                if (dual) { var two = RolledValue(s, rng); if (two == 5) two = 1; second = two; extra += AddResult(s, two, true); }
                s.LastRoll = new() { Id = s.Revision + 1, Owner = s.Active, Value = value, Extra = extra, Second = second };
                Note(s, $"{p.Name} · {Label(value)}{(second is int b ? $" + {Label(b)}" : "")}{(extra == 2 ? "! 반찬맨, 두 번 더!" : extra == 1 ? "! 한 번 더" : "")}");
                CheckAll(s); Settle(s, rng); break;
            }
            case "reroll":
            {
                var r = s.Pending.FirstOrDefault(x => x.Id == action.Result);
                if (s.Phase is not (Roll or Move) || !Has(s, s.Active, "reroll") || p.Rerolled || r is null || r.Value >= 4) throw new ArgumentException("이 결과는 다시 던질 수 없습니다.");
                var choice = Has(s, s.Active, "choice");
                if (choice && action.Value is not (1 or 2)) throw new ArgumentException("도 또는 개를 고르세요.");
                p.Rerolled = true; var value = choice ? action.Value!.Value : RolledValue(s, rng);
                if (Has(s, s.Active, "dual") && value == 5) value = 1;
                Record(s, value);
                if (value == 0) s.Pending.Remove(r); else r.Value = value;
                var extra = value != 0 ? ExtraThrows(s, value) : 0; s.Throws += extra; if (Poisoned(s, value)) extra = 0;
                s.LastRoll = new() { Id = s.Revision + 1, Owner = s.Active, Value = value, Extra = extra, Reroll = true };
                Note(s, $"{p.Name} · 다시 던져 {Label(value)}{(extra == 2 ? "! 반찬맨, 두 번 더!" : "")}"); CheckAll(s); Settle(s, rng);
                break;
            }
            case "move": PlayMove(s, action, rng); break;
            case "recruit":
            {
                if (!RecruitOptions(s).Any(o => o.Reserve == action.Reserve && o.Target == action.Target))
                    throw new ArgumentException("내 말 2개가 완주하고 창고 말과 달리는 말이 있어야 판당 한 번 사용할 수 있습니다.");
                var reserve = p.Tokens.First(t => t.Id == action.Reserve); var target = p.Tokens.First(t => t.Id == action.Target);
                reserve.Path = [.. target.Path]; reserve.Done = false; reserve.Returning = false; p.RecruitUsed = true;
                Note(s, $"{p.Name}: “뒹학 사람좀 모아봐!” {reserve.Id + 1}번 말을 {target.Id + 1}번 말에 업었습니다. 턴 종료!");
                s.Pending = []; s.Throws = 0; Settle(s, rng);
                break;
            }
            case "flick": PlayFlick(s, action, rng); break;
            case "dogs" or "loan" or "doberman" or "chalice" or "lastdance" or "hand" or "loner" or "snipe" or "sneak" or "baduk" or "throwhit"
                or "timetravel" or "assassin" or "heaven" or "bonfire" or "sacrifice" or "truck" or "combo" or "domain":
                UseSkill(s, action, rng); break;
            case "skipFlick":
                if (s.Phase != FlickPhase) throw new ArgumentException("알까기 차례가 아닙니다.");
                s.Phase = Roll;
                break;
            case "flickTimeout":
                if (s.Phase != FlickPhase) throw new ArgumentException("알까기 차례가 아닙니다.");
                Note(s, $"{p.Name} · 알까기 시간 초과! 턴 종료"); s.Pending = []; s.Throws = 0; Settle(s, rng);
                break;
            default: throw new ArgumentException("알 수 없는 행동입니다.");
        }
        s.Revision++;
    }
    private static void PlayMove(JeungYutState s, JeungYutAction action, Func<double> rng)
    {
        var p = s.Players[s.Active];
        var move = LegalMoves(s).FirstOrDefault(m => m.Token == action.Token && m.Result == action.Result && m.Route == action.Route)
            ?? throw new ArgumentException("이동할 수 없는 자리입니다.");
        var result = s.Pending.First(x => x.Id == move.Result); var g = Group(s, s.Active, move.Token);
        var offset = 0;
        if (result.Value > 0 && Has(s, s.Active, "stutter")) { var draw = rng(); offset = draw < .15 ? 1 : draw < .3 ? -1 : 0; }
        var steps = result.Value < 0 ? move.Steps : Math.Max(0, move.Steps + offset);
        var moved = Walk(g[0], steps, move.Route);
        var stumble = offset != 0 ? $" · “성어말?” {(offset > 0 ? "+1" : "−1")}칸! (예정 {move.Steps} → 실제 {steps}칸)" : "";
        s.Pending.RemoveAll(x => x.Id == move.Result);
        // Consume the old boost before applying a newly earned capture boost.
        if (result.Value > 0) { p.Boost = 0; p.StrideUsed = true; }
        var start = g[0].Path.Count;
        var fresh = steps > 0 ? moved.Path.Skip(start).ToList() : [];
        // 히히 똥: stepping on someone else's poop stops the group right there.
        var poop = fresh.FindIndex(node => s.Traps.Any(x => x.Kind == "poop" && x.Node == node && x.Owner != s.Active));
        if (poop >= 0)
        {
            var x = s.Traps.First(x => x.Kind == "poop" && x.Node == fresh[poop] && x.Owner != s.Active); s.Traps.Remove(x);
            moved.Path = [.. g[0].Path, .. fresh.Take(poop + 1)]; moved.Done = false;
            Note(s, $"{p.Name} · {s.Players[x.Owner].Name}의 똥을 밟고 멈췄습니다!");
        }
        // 암살자의 영혼: passing over a soul-bearing piece is fatal.
        var passed = steps > 0 ? moved.Path.Skip(start).Take(Math.Max(0, moved.Path.Count - start - (moved.Done ? 0 : 1))).ToList() : [];
        (int J, JeungYutToken T)? soul = null;
        foreach (var node in passed)
            for (var j = 0; j < s.Players.Count && soul is null; j++)
                if (j != s.Active && s.Players[j].Tokens.FirstOrDefault(t => t.Soul && Position(t) == node) is { } bearer) soul = (j, bearer);
        if (soul is { } hit)
        {
            // The soul went into the whole group, and one strike spends it for all of them.
            foreach (var t in s.Players[hit.J].Tokens.Where(t => Position(t) == Position(hit.T))) t.Soul = false;
            var killed = Bury(s, hit.J, s.Active, g);
            Note(s, $"{s.Players[hit.J].Name}의 암살자의 영혼! {p.Name}의 말 {killed}개가 쓰러졌습니다.");
            if (killed > 0) { CheckAll(s); Settle(s, rng); return; }
        }
        var to = Position(moved);
        var outcome = OnBoard(to) ? Capture(s, s.Active, to, g) : (Caught: 0, Blocked: false, Ids: new List<int>(), Blocker: (string?)null);
        // 어쩌라고아줌마: the attacker visibly goes to the square, gets told off and comes back to where it started.
        if (outcome.Blocker == "aunt")
            s.Bounce = new() { Id = s.Revision + 1, Owner = s.Active, Tokens = [.. g.Select(t => t.Id)], Path = [Position(g[0]), .. steps > 0 ? moved.Path.Skip(start) : [to]], Text = "어쩌라고!" };
        if (!outcome.Blocked)
        {
            foreach (var t in g) { t.Path = [.. moved.Path]; t.Done = moved.Done; if (steps > 0) t.Returning = false; }
            Note(s, $"{p.Name} {string.Join("·", g.Select(t => t.Id + 1))}번 말 {(steps == -1 ? "뒤로 1" : steps.ToString())}칸{stumble}{(moved.Done ? " · 완주!" : "")}");
            if (moved.Done) RelieveDopamine(s, s.Active, "말 완주");
            if (g.Any(t => t.Id == p.KimToken) && moved.Done && p.KimDoneTurn is null) p.KimDoneTurn = p.Turn;
            if (moved.Done && Has(s, s.Active, "marathon") && g.Any(t => t.Id == p.Marathon)) p.WinBy = "마라토너 완주";
            if (result.Value < 0 && outcome.Ids.Contains(0) && Has(s, s.Active, "backcow")) p.WinBy = "소 뒷걸음질 · 빽도로 1번 말 잡기";
            if (Has(s, s.Active, "cannibal") && OnBoard(to))
            {
                var eaten = p.Tokens.Where(t => !g.Contains(t) && Position(t) == to).ToList();
                if (eaten.Count > 0)
                {
                    Fall(s, s.Active, eaten);
                    s.Throws++; Note(s, $"{p.Name} · 카니발리즘! 내 말 {eaten.Count}개를 먹고 한 번 더");
                }
            }
            if (!moved.Done && p.Garlic is { } garlic && garlic.Contains(to))
            {
                p.Garlic = [.. garlic.Where(node => node != to)]; Note(s, $"{p.Name} · 마늘 줍기! ({4 - p.Garlic.Count}/4)");
            }
            var reward = s.Traps.FirstOrDefault(x => x.Node == to && x.Kind == "reward");
            if (reward is not null && !moved.Done) { s.Traps.Remove(reward); s.Throws++; Note(s, $"{p.Name} · 파티 보상! 한 번 더 던집니다."); }
            // Only 덫 and 파티 함정 send pieces home; 똥 merely stops a piece passing over it.
            var trap = s.Traps.FirstOrDefault(x => x.Node == to && (x.Kind is null or "party") && x.Owner != s.Active);
            if (trap is not null && !moved.Done)
            {
                // A trap kills like any augment does: 평화 협정 and shields hold, 화톳불 revives and 다시 출발 applies.
                s.Traps.Remove(trap); var killed = Bury(s, trap.Owner, s.Active, g);
                Note(s, $"{s.Players[trap.Owner].Name}의 {(trap.Kind == "party" ? "파티 함정" : "덫")}! {p.Name}의 말 {killed}개가 대기로 돌아갑니다.");
            }
            else if (steps > 0 && !moved.Done && Has(s, s.Active, "shove")) Shove(s, moved);
            if (outcome.Caught > 0 && result.Value < 4) s.Throws++;
            if (moved.Done && Has(s, s.Active, "finish") && !p.FinishUsed) { s.Throws++; p.FinishUsed = true; Note(s, "완주의 기세 · 한 번 더!"); }
        }
        else if (offset != 0) Note(s, $"{p.Name}{stumble} · {s.Log[0]}");
        CheckAll(s); Settle(s, rng);
    }
    private static void PlayFlick(JeungYutState s, JeungYutAction action, Func<double> rng)
    {
        var p = s.Players[s.Active];
        if (s.Phase != FlickPhase) throw new ArgumentException("알까기 차례가 아닙니다.");
        if (action.PullX is not double pullX || action.PullY is not double pullY) throw new ArgumentException("잘못된 알까기 드래그입니다.");
        var launch = FlickFromPull(pullX, pullY);
        if (launch.Length < FlickMinPull) throw new ArgumentException("알을 조금 더 당긴 뒤 놓으세요.");
        var t = p.Tokens.FirstOrDefault(t => t.Id == action.Token);
        if (t is null || !OnBoard(t)) throw new ArgumentException("판 위의 내 말을 선택하세요.");
        var sourceNode = Position(t); var source = Nodes[sourceNode]; var shooters = Group(s, s.Active, t.Id);
        if (shooters.Any(x => Frozen(p, x))) throw new ArgumentException("묶여 있는 말은 쏠 수 없습니다.");
        var targets = s.Players.Where((_, i) => i != s.Active).SelectMany(o => o.Tokens.Select(Position)).Distinct().Where(OnBoard)
            .Select(node => (Nodes[node].X, Nodes[node].Y, node)).ToList();
        var shot = SimulateFlick(source, launch.Dx, launch.Dy, launch.Power, targets);
        var victim = shot.Hit is null ? -1 : s.Players.FindIndex(o => o != p && o.Tokens.Any(x => Position(x) == shot.Hit));
        s.Flick = new()
        {
            Id = s.Revision + 1, Owner = s.Active, FromX = source.X, FromY = source.Y, ToX = shot.To.X, ToY = shot.To.Y, Hit = shot.Hit,
            SourceNode = sourceNode, SourceTokens = [.. shooters.Select(x => x.Id)], Victim = victim,
            VictimTokens = victim < 0 ? [] : [.. s.Players[victim].Tokens.Where(x => Position(x) == shot.Hit).Select(x => x.Id)],
        };
        if (shot.Hit is not null)
        {
            List<string> taken = [.. s.Players[victim].Tokens.First(x => Position(x) == shot.Hit).Path];
            var result = Capture(s, s.Active, shot.Hit, shooters, flick: true); s.Flick.Outcome = result.Blocked ? "blocked" : "hit"; s.Flick.Blocker = result.Blocker;
            if (result.Caught > 0)
            {
                // A successful flick takes over the victim's square, route included, and ends the turn without a bonus throw.
                foreach (var token in shooters) { token.Path = [.. taken]; token.Returning = false; }
                Note(s, $"{p.Name} · 알까기 명중! 상대 자리를 차지하고 턴 종료");
                var record = s.Flick; s.Pending = []; s.Throws = 0; CheckWin(s, s.Active); Settle(s, rng); s.Flick = record;
                return;
            }
        }
        else
        {
            Fall(s, s.Active, shooters);
            Note(s, $"{p.Name} · 알까기 빗나감! 내 말 {shooters.Count}개가 날아가 탈락했습니다.");
        }
        s.Phase = Roll;
    }
}

public enum JeungYutStatus { Waiting, Playing, Finished }

public sealed class JeungYutSeat
{
    public string Id { get; set; } = "";
    public bool Ready { get; set; }
}

public sealed class JeungYutRoom
{
    public const int MinPlayers = 2, MaxPlayers = 4, MaxTitleLength = 40;
    public static readonly TimeSpan MatchPollInterval = TimeSpan.FromSeconds(.5);
    public Guid Id { get; set; }
    public string Title { get; set; } = "증강윷놀이 방";
    public DateTimeOffset CreatedAt { get; set; }
    public JeungYutStatus Status { get; set; }
    public int Revision { get; set; }
    public int Match { get; set; }
    public List<JeungYutSeat> Players { get; set; } = [];
    public JeungYutState? Game { get; set; }
    public List<string> Winners { get; set; } = [];
    public string? LastMessage { get; set; }
    // When a flick runs out of time; whoever sees it pass first ends that turn for the room.
    public DateTimeOffset? Deadline { get; set; }
    public string? HostId => Players.FirstOrDefault()?.Id;
    public string? CurrentPlayerId => Status == JeungYutStatus.Playing && Game is { } g ? Players[g.Active].Id : null;
    public JeungYutSeat? Find(string id) => Players.FirstOrDefault(p => p.Id == id);
    public int IndexOf(string id) => Players.FindIndex(p => p.Id == id);

    public void SetReady(string id, bool ready, Func<double> rng)
    {
        var player = Find(id) ?? throw new ArgumentException("이 방의 참가자가 아닙니다.");
        if (Status == JeungYutStatus.Playing) throw new ArgumentException("이미 게임이 진행 중입니다.");
        player.Ready = ready; Revision++;
        if (Players.Count < MinPlayers || Players.Any(p => !p.Ready)) return;
        foreach (var p in Players) p.Ready = false;
        Match++; Winners.Clear(); Deadline = null;
        Game = JeungYut.Create([.. Players.Select(p => p.Id)], true, rng);
        Status = JeungYutStatus.Playing;
        LastMessage = $"{Players[Game.Active].Id}님 선! 시계 방향으로 차례가 돌아갑니다.";
    }
    private void CheckAction(string id, int revision)
    {
        CheckPlaying(id);
        if (Revision != revision) throw new ArgumentException("방 상태가 바뀌었습니다. 최신 화면에서 다시 선택해 주세요.");
    }
    private void CheckPlaying(string id)
    {
        if (Find(id) is null) throw new ArgumentException("이 방의 참가자가 아닙니다.");
        if (Status != JeungYutStatus.Playing || Game is null) throw new ArgumentException("게임이 진행 중이 아닙니다.");
    }
    public void Act(string id, int revision, JeungYutAction action, Func<double> rng, DateTimeOffset now)
    {
        CheckPlaying(id);
        if (action.Type == "draftTimeout") throw new ArgumentException("증강 자동 선택은 시간이 다 되면 방에서 처리합니다.");
        if (Game!.Phase == JeungYut.DraftPhase)
        {
            // Everyone picks at once, so a pick is checked against the picker's own seat instead of the turn or revision.
            var seat = IndexOf(id);
            if (Game.Draft?[seat] is null) throw new ArgumentException("이번 증강 선택에 참여하지 않습니다.");
            action.Player = seat;
        }
        else
        {
            CheckAction(id, revision);
            if (CurrentPlayerId != id) throw new ArgumentException("내 차례가 아닙니다.");
        }
        Apply(action, rng, now);
    }
    // Ends a flick once its deadline has passed; returns whether anything changed. The app's drafts have no time limit,
    // so a deadline left on a draft by an older version is simply dropped.
    public bool Expire(DateTimeOffset now, Func<double> rng)
    {
        if (Status != JeungYutStatus.Playing || Game is null || Deadline is not { } deadline || now < deadline) return false;
        if (Game.Phase == JeungYut.FlickPhase) Apply(new() { Type = "flickTimeout" }, rng, now);
        else { Deadline = null; Revision++; }
        return true;
    }
    private void Apply(JeungYutAction action, Func<double> rng, DateTimeOffset now)
    {
        JeungYut.Act(Game!, action, rng);
        Revision++; LastMessage = Game!.Log.FirstOrDefault();
        Deadline = Game.Phase == JeungYut.FlickPhase ? now + TimeSpan.FromSeconds(JeungYut.FlickSeconds) + JeungYut.FlickGrace : null;
        if (Game.Winner is int winner) Finish([Players[winner].Id], $"{Players[winner].Id} 승리! {Game.WinReason}");
    }
    // Resigning ends the match: whoever else has finished the most pieces wins, sharing the win on a tie.
    public void Resign(string id, int revision)
    {
        CheckAction(id, revision);
        var others = Players.Select((p, i) => (p.Id, Done: Game!.Players[i].Tokens.Count(t => t.Done))).Where(p => p.Id != id).ToList();
        var best = others.Max(p => p.Done);
        Revision++;
        Finish([.. others.Where(p => p.Done == best).Select(p => p.Id)], $"{id} 기권 · 완주한 말이 가장 많은 사람이 승리");
    }
    private void Finish(List<string> winners, string message)
    {
        Winners = winners; LastMessage = message; Status = JeungYutStatus.Finished; Deadline = null;
    }
    public JeungYutRoom Copy() => JsonSerializer.Deserialize<JeungYutRoom>(JsonSerializer.Serialize(this))!;
}

public sealed class JeungYutDatabase
{
    public int Version { get; set; } = 1;
    public List<JeungYutRoom> Rooms { get; set; } = [];
    public List<Guid> DeletedRoomIds { get; set; } = [];
}

public sealed record JeungYutSnapshot(List<JeungYutRoom> Rooms, List<Guid> DeletedRoomIds);

public sealed class JeungYutStore
{
    public string Folder { get; }
    public string FilePath => Path.Combine(Folder, "ddongvoid-jeungyut.json");
    private readonly Func<double> rng;
    private readonly Func<DateTimeOffset> clock;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public JeungYutStore(string folder, Func<double>? rng = null, Func<DateTimeOffset>? clock = null)
    {
        Folder = Path.GetFullPath(folder); this.rng = rng ?? Random.Shared.NextDouble; this.clock = clock ?? (() => DateTimeOffset.UtcNow);
    }
    private static JeungYutDatabase Validate(JeungYutDatabase? db)
    {
        if (db is null || db.Version != 1 || db.Rooms is null || db.DeletedRoomIds is null ||
            db.DeletedRoomIds.Any(id => id == Guid.Empty) || db.DeletedRoomIds.Distinct().Count() != db.DeletedRoomIds.Count ||
            db.Rooms.Select(r => r?.Id).Distinct().Count() != db.Rooms.Count) throw new JsonException();
        foreach (var r in db.Rooms)
        {
            if (r is null || r.Id == Guid.Empty || db.DeletedRoomIds.Contains(r.Id) ||
                string.IsNullOrWhiteSpace(r.Title) || r.Title.Length > JeungYutRoom.MaxTitleLength ||
                r.Players is null || r.Players.Count is < 1 or > JeungYutRoom.MaxPlayers ||
                r.Players.Any(p => p is null || string.IsNullOrWhiteSpace(p.Id)) ||
                r.Players.Select(p => p.Id).Distinct().Count() != r.Players.Count ||
                !Enum.IsDefined(r.Status) || r.Revision < 0 || r.Match < 0 ||
                r.Winners is null || r.Winners.Distinct().Count() != r.Winners.Count || r.Winners.Any(id => r.Find(id) is null))
                throw new JsonException();
            if (r.Status == JeungYutStatus.Waiting)
            {
                if (r.Winners.Count != 0 || r.Game is not null) throw new JsonException();
            }
            else if (r.Game is not { } g || g.Players is null || g.Players.Count != r.Players.Count || g.Active < 0 || g.Active >= r.Players.Count ||
                g.Pending is null || g.Offers is null || g.Log is null || g.Traps is null || g.Snipes is null ||
                (g.Draft is not null && g.Draft.Count != r.Players.Count) ||
                g.Players.Any(p => p is null || p.Augments is null || p.Tokens is null || p.Tokens.Count is < 3 or > 5 || p.Tokens.Any(t => t is null || t.Path is null)) ||
                (r.Status == JeungYutStatus.Playing && r.Winners.Count != 0) ||
                (r.Status == JeungYutStatus.Finished && r.Winners.Count == 0))
                throw new JsonException();
        }
        return db;
    }
    private async Task<JeungYutDatabase> ReadAsync(CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                await using var file = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                    4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
                return Validate(await JsonSerializer.DeserializeAsync<JeungYutDatabase>(file, JsonOptions, cancellation).ConfigureAwait(false));
            }
            catch (IOException ex) when (attempt < 20 && (ex.HResult & 0xffff) is 32 or 33)
            { await Task.Delay(25, cancellation).ConfigureAwait(false); }
            catch (FileNotFoundException) { return new(); }
            catch (DirectoryNotFoundException) { return new(); }
            catch (JsonException ex) { throw new InvalidDataException("증강윷놀이 JSON 형식이 올바르지 않습니다. 기존 방을 보호하기 위해 파일을 보존했습니다.", ex); }
        }
    }
    private T Write<T>(Func<JeungYutDatabase, T> action) => SharedFile.Locked(FilePath, ".ddongvoid-jeungyut.lock", true,
        "다른 PC에서 증강윷놀이 정보를 저장 중입니다. 잠시 후 다시 시도해 주세요.", () =>
        {
            var db = ReadAsync().GetAwaiter().GetResult();
            var finished = db.Rooms.ToDictionary(r => r.Id, r => r.Status == JeungYutStatus.Finished);
            var result = action(db); Validate(db);
            GameResultStore.RecordFinished(Folder, GameResultStore.JeungYut, db.Rooms, finished,
                r => (r.Id, r.Revision, r.Status == JeungYutStatus.Finished, r.Players.Select(p => p.Id).ToList(), r.Winners));
            SharedFile.WriteAtomic(FilePath, db, JsonOptions); return result;
        });
    private static JeungYutRoom Room(JeungYutDatabase db, Guid id) => db.Rooms.FirstOrDefault(r => r.Id == id)
        ?? throw new ArgumentException("방이 사라졌습니다. 방 목록에서 다시 골라 주세요.");
    public async Task<JeungYutSnapshot> SnapshotAsync(CancellationToken cancellation = default)
    {
        var db = await ReadAsync(cancellation).ConfigureAwait(false);
        return new(db.Rooms.OrderBy(r => r.CreatedAt).ToList(), db.DeletedRoomIds.ToList());
    }
    public List<JeungYutRoom> Rooms() => SnapshotAsync().GetAwaiter().GetResult().Rooms;
    public JeungYutRoom Create(string userId, string title)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("방 제목을 입력해 주세요.");
        title = title.Trim();
        if (title.Length > JeungYutRoom.MaxTitleLength) throw new ArgumentException($"방 제목은 {JeungYutRoom.MaxTitleLength}자까지 입력할 수 있습니다.");
        return Write(db =>
        {
            var room = new JeungYutRoom { Id = Guid.NewGuid(), Title = title, CreatedAt = clock(), Players = [new() { Id = userId }] };
            db.Rooms.Add(room); return room.Copy();
        });
    }
    private JeungYutRoom? Member(Guid id, string userId) =>
        ReadAsync().GetAwaiter().GetResult().Rooms.FirstOrDefault(r => r.Id == id && r.Find(userId) is not null);
    // Re-entering a room you already play in only reads it, so a failing shared-folder write can never lock you out of your own game.
    public JeungYutRoom Join(Guid id, string userId) => Member(id, userId) is { } current ? current.Copy() : Write(db =>
    {
        var room = Room(db, id);
        if (room.Find(userId) is not null) return room.Copy();
        if (room.Status != JeungYutStatus.Waiting) throw new ArgumentException("이미 시작했거나 종료한 방입니다.");
        if (room.Players.Count >= JeungYutRoom.MaxPlayers) throw new ArgumentException($"이미 {JeungYutRoom.MaxPlayers}명이 참가한 방입니다.");
        room.Players.Add(new() { Id = userId }); room.Revision++; return room.Copy();
    });
    private JeungYutRoom Act(Guid id, Action<JeungYutRoom> action) => Write(db =>
    {
        var room = Room(db, id); action(room); return room.Copy();
    });
    public JeungYutRoom SetReady(Guid id, string userId, bool ready) => Act(id, room => room.SetReady(userId, ready, rng));
    public JeungYutRoom Play(Guid id, string userId, int revision, JeungYutAction action) => Act(id, room => room.Act(userId, revision, action, rng, clock()));
    // Only participants may let the clock run out, and only once it really has.
    public JeungYutRoom Expire(Guid id, string userId) => Act(id, room =>
    {
        if (room.Find(userId) is null) throw new ArgumentException("이 방의 참가자가 아닙니다.");
        room.Expire(clock(), rng);
    });
    public JeungYutRoom Resign(Guid id, string userId, int revision) => Act(id, room => room.Resign(userId, revision));
    public void DeleteRoom(Guid id, string userId) => Write(db =>
    {
        var room = Room(db, id);
        if (room.HostId != userId) throw new ArgumentException("방장만 방을 없앨 수 있습니다.");
        db.Rooms.Remove(room);
        db.DeletedRoomIds.Add(id);
        return true;
    });
    public void Leave(Guid id, string userId) => Write(db =>
    {
        var room = Room(db, id);
        if (room.Find(userId) is null) throw new ArgumentException("이 방의 참가자가 아닙니다.");
        if (room.Status == JeungYutStatus.Playing) return false; // Closing the view preserves an ongoing game.
        room.Players.RemoveAll(p => p.Id == userId);
        foreach (var player in room.Players) player.Ready = false;
        room.Status = JeungYutStatus.Waiting; room.Game = null; room.Winners.Clear(); room.LastMessage = null; room.Deadline = null;
        room.Revision++;
        if (room.Players.Count == 0) { db.Rooms.Remove(room); db.DeletedRoomIds.Add(id); }
        return true;
    });
}
