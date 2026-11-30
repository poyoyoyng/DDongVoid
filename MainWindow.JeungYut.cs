using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DDongVoid.Core;

namespace DDongVoid;

public partial class MainWindow
{
    private readonly DispatcherTimer yutTimer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
    private Guid? yutRoomId;
    private JeungYutRoom? yutRoom;
    private List<JeungYutRoom> yutRooms = [];
    private string? yutDrawn;
    private bool yutTimerHooked, yutSyncing;
    private int yutStateVersion;
    private CancellationTokenSource? yutSyncCancellation;
    private Task? yutActivePoll;
    private string yutSyncNote = "동기화 확인 중…";
    private TextBlock? yutSyncStatus;
    // Resigning takes two presses: the first arms the button for this room revision only.
    private (Guid Room, int Revision)? yutResignArmed;
    // Which throw result and which of my pieces are picked; both only narrow down the move buttons.
    private int? yutSelectedResult, yutSelectedToken;
    // Ticks the flick countdown between polls, sends my flick's timeout and lets the room end a flick nobody finished.
    private readonly DispatcherTimer yutCountdown = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(200) };
    private bool yutCountdownHooked;
    private TextBlock? yutClockText;
    // The flick clock starts when this screen first shows the flick, so throw and flight animations never eat into the 3 seconds.
    private (string Key, double EndsAt, bool Sent)? yutFlickClock;
    private DateTimeOffset? yutExpireAsked;
    private readonly List<(string Text, string Color)> yutHints = [];
    private System.Windows.Controls.Primitives.Popup? yutAugmentInfo;
    private const double YutBoardSide = 236;
    private static readonly string[] YutPieceFill = ["#3B82F6", "#E5484D", "#8B5CF6", "#D99A00"];
    private static readonly string[] YutInk = ["#99CFFF", "#F4B69D", "#D5B2FF", "#FFE29A"];
    private bool InYutMatch => yutRoom?.Status == JeungYutStatus.Playing;
    private JeungYutStore NewYutStore() => new(store.Folder);

    private void StartYutTimer()
    {
        if (!yutTimerHooked) { yutTimer.Tick += async (_, _) => await PollYutAsync(); yutTimerHooked = true; }
        UpdateYutPollInterval(); yutTimer.Start();
        if (!yutCountdownHooked) { yutCountdown.Tick += (_, _) => TickYutCountdown(); yutCountdownHooked = true; }
        yutCountdown.Start();
    }
    private static string YutFlickKey(JeungYutState game) => $"{game.Round}:{game.Active}:{game.Players[game.Active].Turn}";
    // The countdown line of a flick (this screen's own clock). Drafts have no time limit in the app.
    private void ShowYutClock(JeungYutRoom room, JeungYutState game)
    {
        if (yutClockText is null) return;
        if (game.Phase == JeungYut.FlickPhase && yutFlickClock is { } clock && clock.Key == YutFlickKey(game))
        {
            var left = Math.Max(0, clock.EndsAt - YutNow);
            yutClockText.Text = $"⏱ {Math.Ceiling(left / 1000)}초 · {JeungYut.FlickSeconds}초 안에 쏘지 않으면 턴이 끝나요!";
            yutClockText.Foreground = Theme.Paint(left <= 1000 ? "#F4B69D" : "#A7F3CE");
        }
    }
    private void TickYutCountdown()
    {
        if (panel != "jeungyut-room" || yutRoom is not { Status: JeungYutStatus.Playing, Game: { } game } room || userId is null)
        {
            if (yutRoomId is null) yutCountdown.Stop();
            return;
        }
        var now = DateTimeOffset.UtcNow;
        ShowYutClock(room, game);
        if (game.Phase == JeungYut.FlickPhase && yutFlickClock is { } clock && clock.Key == YutFlickKey(game))
        {
            // A request already in flight (a shot being sent) gets to finish before the clock decides.
            if (clock.EndsAt <= YutNow && !clock.Sent && !busy && !YutAnimating && room.CurrentPlayerId == userId)
            {
                yutFlickClock = clock with { Sent = true };
                YutPlay(room, new() { Type = "flickTimeout" });
            }
        }
        // The room's own deadline is the backstop: any participant who sees a flick's deadline pass ends that turn for the room.
        if (room.Deadline is { } deadline && now >= deadline && yutExpireAsked != deadline && !busy)
        {
            yutExpireAsked = deadline;
            _ = RunYutAsync((s, id) => s.Expire(room.Id, id));
        }
    }
    private void UpdateYutPollInterval()
    {
        var interval = InYutMatch ? JeungYutRoom.MatchPollInterval : TimeSpan.FromSeconds(1);
        if (yutTimer.Interval != interval) yutTimer.Interval = interval;
    }
    private void DetachYutRoom()
    {
        yutTimer.Stop(); yutCountdown.Stop(); yutSyncCancellation?.Cancel(); yutStateVersion++;
        yutRoomId = null; yutRoom = null; yutDrawn = null; yutSyncStatus = null; yutResignArmed = null;
        yutSelectedResult = null; yutSelectedToken = null; yutClockText = null; yutFlickClock = null; yutExpireAsked = null;
        if (yutAugmentInfo is not null) { yutAugmentInfo.IsOpen = false; yutAugmentInfo = null; }
        StopYutAnimations(); yutAnimationScope = null;
    }
    private void ShowYutLobby()
    {
        if (!RequireLogin()) return;
        DetachSlapRoom(); DetachCiaoRoom(); DetachOneCardRoom(); DetachYachtRoom(); DetachOmokRoom(); DetachYutRoom();
        DrawYutLobby(); StartYutTimer(); _ = PollYutAsync();
    }
    private void DrawYutLobby()
    {
        var signature = "lobby|" + userId + "|" + JsonSerializer.Serialize(yutRooms);
        if (panel == "jeungyut-lobby" && yutDrawn == signature) return;
        yutDrawn = signature;
        BeginPanel("jeungyut-lobby", "증강윷놀이 · 2~4인 개인전", "증강윷놀이", "");
        AddYutSyncControls();
        AddButton("방 만들기", CreateYutRoom, true);
        AddButton("규칙 · 증강 도감", ShowYutGuide);
        var mine = yutRooms.Where(r => r.Find(userId!) is not null).OrderByDescending(r => r.CreatedAt).ToList();
        var others = yutRooms.Where(r => r.Find(userId!) is null).OrderByDescending(r => r.CreatedAt).ToList();
        AddText($"내가 참가한 방 · {mine.Count}개", 13, "#A7F3CE", 12, 6, true);
        if (mine.Count == 0) AddText("참가 중인 방이 없어요.", 11, "#91AB9C", 0, 6);
        foreach (var room in mine) AddYutRoomEntry(room);
        AddText($"다른 방 · {others.Count}개", 13, "#A7F3CE", 12, 6, true);
        foreach (var room in others) AddYutRoomEntry(room);
        AddButton("돌아가기", () => { DetachYutRoom(); ShowGameList(); });
    }
    private void AddYutRoomEntry(JeungYutRoom room)
    {
        var me = room.Find(userId!);
        var state = room.Status switch
        {
            JeungYutStatus.Playing => me is null ? "게임 중" : $"{room.Game!.Players[room.Game.Active].Turn}번째 턴 · 이어하기",
            JeungYutStatus.Finished => "결과 보기",
            _ => me is not null ? (me.Ready ? "준비 완료 · 다른 참가자 대기" : "준비 대기 · 이어하기")
                : room.Players.Count >= JeungYutRoom.MaxPlayers ? "가득 참" : "참가 가능",
        };
        var players = string.Join(" · ", room.Players.Select(p => p.Id));
        var button = AddButton($"{room.Title}   ·   {room.Players.Count}/{JeungYutRoom.MaxPlayers}\n{players}\n{state}",
            () => _ = RunYutAsync((s, id) => s.Join(room.Id, id)));
        button.Tag = room.Id;
        button.IsEnabled = me is not null || state == "참가 가능";
        button.Content = new TextBlock { Text = (string)button.Content, TextWrapping = TextWrapping.Wrap };
    }
    private void CreateYutRoom()
    {
        if (!RequireLogin()) return;
        DetachYutRoom();
        BeginPanel("jeungyut-create", "증강윷놀이 · 2~4인 개인전", "방 만들기", "방 목록에 표시할 제목을 입력해 주세요.");
        AddText($"방 제목 · 최대 {JeungYutRoom.MaxTitleLength}자", 12, "#B6C7BC", 0, 6);
        var title = new TextBox { Name = "YutRoomTitle", MaxLength = JeungYutRoom.MaxTitleLength, Margin = new Thickness(0, 0, 0, 12) };
        System.Windows.Automation.AutomationProperties.SetName(title, "방 제목"); DialogContent.Children.Add(title);
        AddButton("방 만들기", () =>
        {
            var input = title.Text;
            _ = RunYutAsync((s, id) => s.Create(id, input));
        }, true);
        AddButton("취소", ShowYutLobby); title.Focus();
    }
    private void ShowYutGuide()
    {
        DetachYutRoom();
        BeginPanel("jeungyut-guide", "SAME BOARD. NEW POSSIBILITIES.", "규칙 · 증강 도감", "");
        AddText("· 각자 말 4개를 먼저 모두 완주시키면 승리합니다. 도·개·걸·윷·모는 1~5칸, 빽도는 지나온 길로 1칸 뒤로 갑니다.\n" +
            "· 첫 칸에서 빽도가 나오면 출발·도착 칸에 서고, 다음 이동에서 바로 완주합니다.\n" +
            "· 윷·모와 잡기는 한 번 더 던집니다. 상대가 있는 칸에 정확히 도착하면 묶음 전체를 대기로 보냅니다. 내 말끼리 만나면 업고 함께 움직입니다.\n" +
            "· 오른쪽 위·왼쪽 위 모서리에서 이동을 시작하면 지름길을 고를 수 있고, 중앙에 멈췄다면 다음에 빠른 출구를 고를 수 있습니다.\n" +
            "· 첫 차례(선)는 무작위이고, 이름표 순서대로 돌아갑니다.\n" +
            "· 선 플레이어의 3·6·9번째 턴에 모두 동시에 무작위 증강 3개 중 하나를 고릅니다. 고를 때마다 다시 제안받기 1번이 있고, 시간 제한 없이 모두 고르면 이어집니다.\n" +
            $"· 알까기는 {JeungYut.FlickSeconds}초 안에 쏘지 않으면 턴이 끝납니다.", 11.5, "#C9D6CF", 0, 10);
        foreach (var a in JeungYut.Augments)
        {
            var card = new StackPanel();
            card.Children.Add(new TextBlock { Text = $"{a.Icon}  {a.Name}", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = YutTierBrush(a.Tier) });
            card.Children.Add(new TextBlock { Text = $"{YutTierName(a.Tier)} / {a.Kind}", FontSize = 9.5, Foreground = Theme.Paint("#91AB9C"), Margin = new Thickness(0, 1, 0, 2) });
            card.Children.Add(new TextBlock { Text = a.Desc, FontSize = 11, Foreground = Theme.Paint("#C9D6CF"), TextWrapping = TextWrapping.Wrap });
            DialogContent.Children.Add(new Border { Child = card, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 5),
                CornerRadius = new CornerRadius(8), Background = Theme.Paint("#0F1A16") });
        }
        AddButton("돌아가기", ShowYutLobby, true);
    }
    private static SolidColorBrush YutTierBrush(string tier) => Theme.Paint(tier switch { "prism" => "#D5B2FF", "gold" => "#FFE29A", _ => "#C9D6CF" });
    private static string YutTierName(string tier) => tier switch { "prism" => "PRISMATIC", "gold" => "GOLD", _ => "SILVER" };
    private async Task RunYutAsync(Func<JeungYutStore, string, JeungYutRoom?> action)
    {
        if (busy || userId is null) return;
        var yutStore = NewYutStore(); var me = userId;
        var previousId = yutRoomId;
        var version = ++yutStateVersion;
        yutSyncCancellation?.Cancel();
        busy = true;
        var refresh = false;
        try
        {
            var room = await RunOnShare(() => action(yutStore, me));
            if (version != yutStateVersion || userId != me || store.Folder != yutStore.Folder) return;
            yutRoom = room; yutRoomId = room?.Id;
            if (room is null)
            {
                yutRooms.RemoveAll(r => r.Id == previousId); ShowYutLobby(); return;
            }
            yutRooms.RemoveAll(r => r.Id == room.Id); yutRooms.Add(room);
            yutDrawn = null; DrawYutRoom(); StartYutTimer(); refresh = true;
        }
        catch (Exception ex) when (IsUserError(ex))
        {
            if (version == yutStateVersion && userId == me && store.Folder == yutStore.Folder)
            {
                SetMessage(ShareErrorText(ex, "증강윷놀이 동작")); refresh = true;
            }
        }
        finally { busy = false; }
        if (refresh && version == yutStateVersion) await PollYutAsync();
    }
    private void SetYutSyncNote(string note)
    {
        yutSyncNote = note;
        if (yutSyncStatus is not null)
        {
            yutSyncStatus.Text = note;
            yutSyncStatus.ToolTip = YutSyncDetails();
        }
    }
    private string YutSyncDetails() => $"앱 버전: {UpdateService.CurrentVersion}\n저장 파일: {System.IO.Path.Combine(store.Folder, "ddongvoid-jeungyut.json")}"
        + (yutRoom is { } room ? $"\n방 ID: {room.Id}\n방 수정 번호: {room.Revision}" : "");
    private void AddYutSyncControls()
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, panel == "jeungyut-room" ? 6 : 10), ToolTip = store.Folder };
        var refresh = new Button { Content = "새로고침", Padding = new Thickness(9, 4, 9, 4), FontSize = 11 };
        refresh.Click += async (_, _) => await RefreshYutAsync();
        DockPanel.SetDock(refresh, Dock.Right); row.Children.Add(refresh);
        yutSyncStatus = new TextBlock { Name = "YutSyncStatus", Text = yutSyncNote, FontSize = 10,
            Foreground = Theme.Paint(Color.FromRgb(145, 171, 156)), VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap, ToolTip = YutSyncDetails() };
        row.Children.Add(yutSyncStatus); DialogContent.Children.Add(row);
    }
    private async Task RefreshYutAsync()
    {
        if (busy || userId is null) return;
        var version = yutStateVersion;
        var active = yutActivePoll;
        yutSyncCancellation?.Cancel();
        if (active is not null) await active;
        if (version != yutStateVersion) return;
        // A manual refresh also rebuilds the controls when the file contents are unchanged.
        yutDrawn = null;
        SetYutSyncNote("다시 확인 중…");
        StartYutTimer();
        await PollYutAsync();
    }
    private Task PollYutAsync()
    {
        if (busy || yutSyncing || userId is null) return Task.CompletedTask;
        if (yutRoomId is null && panel != "jeungyut-lobby") { yutTimer.Stop(); return Task.CompletedTask; }
        return yutActivePoll = PollYutCoreAsync();
    }
    private async Task PollYutCoreAsync()
    {
        var yutStore = NewYutStore(); var me = userId!; var roomId = yutRoomId; var version = yutStateVersion;
        using var cancellation = new CancellationTokenSource();
        yutSyncCancellation = cancellation; yutSyncing = true;
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            deadline.CancelAfter(TimeSpan.FromSeconds(8));
            var readToken = deadline.Token;
            var snapshot = await Task.Run(() => yutStore.SnapshotAsync(readToken), readToken).WaitAsync(readToken);
            if (version != yutStateVersion || userId != me || store.Folder != yutStore.Folder || roomId != yutRoomId) return;
            var rooms = snapshot.Rooms;
            if (roomId is Guid id)
            {
                var room = rooms.FirstOrDefault(r => r.Id == id && r.Find(me) is not null);
                if (room is null)
                {
                    if (snapshot.DeletedRoomIds.Contains(id))
                    {
                        yutRooms = rooms;
                        ShowYutLobby();
                        SetMessage("방장이 방을 삭제했습니다. 방 목록으로 돌아왔습니다.");
                        return;
                    }
                    // Missing data is not proof of deletion: keep the last room until a
                    // snapshot includes it again or explicitly confirms its removal.
                    yutDrawn = null;
                    SetYutSyncNote("방 정보 재확인 중…");
                    if (panel == "jeungyut-room") SetMessage("방 정보를 확인하지 못했습니다. 현재 방을 유지하고 다시 확인합니다.");
                    return;
                }
                yutRoom = room;
            }
            yutRooms = rooms; UpdateYutPollInterval(); SetYutSyncNote($"자동 갱신 · {DateTime.Now:HH:mm:ss}");
            if (panel == "jeungyut-room") DrawYutRoom();
            else if (panel == "jeungyut-lobby") DrawYutLobby();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex) when (IsUserError(ex) || ex is OperationCanceledException)
        {
            LogError("증강윷놀이 조회", ex);
            if (version == yutStateVersion && userId == me && store.Folder == yutStore.Folder && panel.StartsWith("jeungyut"))
            {
                SetYutSyncNote("조회 실패 · 자동 재시도 중");
                SetMessage("증강윷놀이 정보를 불러오지 못했습니다. 공유 폴더 연결을 확인해 주세요."); yutDrawn = null;
            }
        }
        finally
        {
            if (ReferenceEquals(yutSyncCancellation, cancellation)) yutSyncCancellation = null;
            yutSyncing = false;
        }
    }
    private void ShowYutRoom()
    {
        yutDrawn = null; DrawYutRoom(); StartYutTimer(); _ = PollYutAsync();
    }
    private void YutPlay(JeungYutRoom room, JeungYutAction action)
    {
        if (busy || YutAnimating) return;
        yutSelectedToken = null;
        _ = RunYutAsync((s, id) => s.Play(room.Id, id, room.Revision, action));
    }
    // Keeps the picked result and piece only while they still exist, defaulting to the first result.
    private void NormalizeYutSelection(JeungYutState game, bool mine)
    {
        if (!mine) { yutSelectedResult = null; yutSelectedToken = null; return; }
        if (!game.Pending.Any(r => r.Id == yutSelectedResult)) yutSelectedResult = game.Pending.FirstOrDefault()?.Id;
        if (yutSelectedToken is int token && game.Players[game.Active].Tokens.FirstOrDefault(t => t.Id == token) is not { Done: false }) yutSelectedToken = null;
    }
    private void DrawYutRoom()
    {
        if (yutRoom is not { } room || userId is null || room.Find(userId) is not { } me) { ShowYutLobby(); return; }
        if (yutResignArmed is { } armed && armed != (room.Id, room.Revision)) yutResignArmed = null;
        DetectYutAnimations(room);
        var game = room.Game;
        var playing = room.Status == JeungYutStatus.Playing;
        var finished = room.Status == JeungYutStatus.Finished;
        var myTurn = playing && room.CurrentPlayerId == userId;
        var drafting = playing && game!.Phase == JeungYut.DraftPhase;
        var myDraft = drafting && game!.Draft?[room.IndexOf(userId)] is { Done: false };
        if (game is not null) NormalizeYutSelection(game, myTurn && !drafting);
        var signature = "room|" + userId + "|" + yutResignArmed + "|" + yutSelectedResult + "|" + yutSelectedToken + "|" + YutAnimationKey() + "|" + JsonSerializer.Serialize(room);
        yutDrawnAnimation = YutAnimationKey();
        if (panel == "jeungyut-room" && yutDrawn == signature) return;
        yutDrawn = signature; yutFrames.Clear(); yutClockText = null; yutHints.Clear();
        var title = finished ? room.Winners.Contains(userId) ? room.Winners.Count > 1 ? "공동 승리!" : "이겼어요!" : "아쉽게 졌어요"
            : !playing ? "준비되면 시작!"
            : drafting ? myDraft ? "증강 선택 · 모두 동시에" : "모두 증강을 고르는 중"
            : myTurn && yutThrow is not null ? "내 차례 · 윷 던지는 중"
            : myTurn ? game!.Phase switch
            {
                JeungYut.Augment => "내 차례 · 증강 선택",
                JeungYut.JinxPhase => "내 차례 · 징크스",
                JeungYut.FlickPhase => "내 차례 · 알까기",
                _ => game.Throws > 0 ? "내 차례 · 윷 던지기" : "내 차례 · 말 이동",
            }
            : $"{room.CurrentPlayerId}님의 차례";
        var eyebrow = playing ? $"{game!.Players[game.Active].Turn}번째 턴" : finished ? "GAME OVER" : "WAITING ROOM";
        BeginPanel("jeungyut-room", $"증강윷놀이 · {room.Title} · {eyebrow}", title, "");
        AddYutSyncControls();
        if (game is not null)
        {
            var layout = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition());
            var board = YutBoard(room, game, myTurn);
            // Everyone's pieces as colored circles right under the board, where they are easy to press.
            var trays = new WrapPanel { Name = "YutTrays", Width = YutBoardSide, Margin = new Thickness(0, 5, 0, 0) };
            foreach (var seat in JeungYut.TurnOrder(room.Players.Count)) trays.Children.Add(YutTray(room, seat, game.Players[seat]));
            layout.Children.Add(new StackPanel { Children = { board, trays } });
            var side = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
            // Name plates follow the turn order, so the list reads as who plays next.
            foreach (var seat in JeungYut.TurnOrder(room.Players.Count)) side.Children.Add(YutPlate(room, seat));
            Grid.SetColumn(side, 1); layout.Children.Add(side);
            DialogContent.Children.Add(layout);
            if (finished) AddText(room.LastMessage ?? "", 11.5, "#FFE29A", 2, 6, true);
            else AddYutActions(room, game, myTurn);
            // The log would give the throw away before the sticks land.
            if (yutThrow is null) AddYutLog(game);
        }
        else
        {
            for (var seat = 0; seat < JeungYutRoom.MaxPlayers; seat++) DialogContent.Children.Add(YutPlate(room, seat));
            AddText("2~4명이 모두 준비 완료를 누르면 시작해요.\n첫 차례(선)는 무작위이고, 이름표 순서대로 돌아갑니다.", 11, "#91AB9C", 4, 6);
        }
        var actions = new System.Windows.Controls.Primitives.UniformGrid { Name = "YutRoomActions", Rows = 1, Margin = new Thickness(-2, 0, -2, 0) };
        void Action(string text, Action click, bool primary = false, string? hint = null)
        {
            var button = AddButton(text, click, primary);
            DialogContent.Children.Remove(button);
            button.Margin = new Thickness(2, 3, 2, 3); button.Padding = new Thickness(4, button.Padding.Top, 4, button.Padding.Bottom); button.ToolTip = hint;
            button.Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(button, text);
            actions.Children.Add(button);
        }
        if (playing)
            Action(yutResignArmed is null ? "기권하기" : "정말 기권할까요?", () =>
            {
                if (yutResignArmed is null) { yutResignArmed = (room.Id, room.Revision); DrawYutRoom(); return; }
                yutResignArmed = null;
                _ = RunYutAsync((s, id) => s.Resign(room.Id, id, room.Revision));
            }, yutResignArmed is not null, "기권하면 게임이 끝나고, 남은 사람 중 완주한 말이 가장 많은 사람이 이겨요.");
        else
            Action(me.Ready ? "준비 취소" : finished ? "다시 하기" : "준비 완료",
                () => _ = RunYutAsync((s, id) => s.SetReady(room.Id, id, !me.Ready)), !me.Ready, finished && !me.Ready ? "모두 준비 완료하면 새 판을 시작해요." : null);
        Action("방 목록으로", ShowYutLobby, hint: playing ? "게임은 그대로 유지돼요. 목록에서 다시 들어올 수 있어요." : "참가는 유지돼요.");
        if (room.HostId == userId)
            Action("방 없애기", () => _ = RunYutAsync((s, id) => { s.DeleteRoom(room.Id, id); return null; }), hint: "방장만 방을 없앨 수 있어요.");
        if (!playing) Action("방 나가기", () => _ = RunYutAsync((s, id) => { s.Leave(room.Id, id); return null; }));
        DialogContent.Children.Add(actions);
        foreach (var (text, color) in yutHints) AddText(text, 10.5, color, 2, 2);
    }
    private static string YutRouteName(string route) => route switch { "shortcut" => "지름길", "short" => "빠른 출구", "long" => "왼쪽 경유", _ => "이동" };
    private static string YutPlaceName(string node) => node switch
    {
        JeungYut.Finish => "완주 ⚑", JeungYut.Home => "대기로", "c" => "중앙", "o0" => "도착 칸", "o5" or "o10" or "o15" => "모서리", _ => "칸",
    };
    // The throw results, the throw and move buttons, and the augment / flick / recruit choices of the player to move.
    // Guidance for this turn, shown at the very bottom of the room so the controls stay on top.
    private void YutHint(string text, string color = "#91AB9C") => yutHints.Add((text, color));
    private void AddYutActions(JeungYutRoom room, JeungYutState game, bool mine)
    {
        var p = game.Players[game.Active];
        // While the sticks are in the air or a flicked piece is flying, the stage replaces the controls.
        if (yutThrow is { } toss) { AddYutThrowStage(game, toss.Roll, toss.Owner); return; }
        if (yutFlight is { } flight) { AddYutFlightResult(flight.Shot); return; }
        if (yutBounce is not null)
        {
            AddText("“어쩌라고!”", 22, "#E5484D", 2, 2, true).Name = "YutShrug";
            AddText("상대가 잡기를 무시했어요! 공격한 말은 원래 자리로 돌아갑니다.", 11, "#C9D6CF", 0, 6);
            return;
        }
        if (game.LastRoll is { } roll && roll.Id == game.Revision) AddYutThrow(game, roll);
        else if (game.Log.FirstOrDefault(text => !text.EndsWith("번째 턴")) is { } latest) AddText(latest, 11, "#F4C59D", 0, 6);
        if (game.Phase == JeungYut.DraftPhase) { AddYutDraft(room, game); return; }
        if (game.Phase == JeungYut.Augment)
        {
            if (!mine) { YutHint($"{p.Name}님이 증강을 고르고 있어요."); return; }
            AddText($"전략이 바뀌는 순간 · {JeungYut.DraftsOf(p) + 1}/3 증강. 하나를 고르세요.", 11.5, "#A7F3CE", 0, 4, true);
            AddYutOffers(room, game.Offers, p.DraftRerolls);
            return;
        }
        if (game.Phase == JeungYut.JinxPhase)
        {
            if (!mine) { YutHint($"{p.Name}님이 징크스 대상을 고르고 있어요."); return; }
            AddYutJinxTargets(room, game, game.Active);
            return;
        }
        if (game.Phase == JeungYut.FlickPhase)
        {
            var key = YutFlickKey(game);
            if (yutFlickClock?.Key != key) yutFlickClock = (key, YutNow + JeungYut.FlickSeconds * 1000, false);
            yutClockText = AddText("", 13, "#A7F3CE", 0, 4, true); ShowYutClock(room, game);
            if (!mine) { YutHint($"{p.Name}님이 알까기를 조준하고 있어요."); return; }
            YutHint("당기고, 놓고, 날려요! 판 위의 내 말을 마우스로 뒤로 당겼다 놓으면 반대쪽으로 날아가요. 길게 당길수록 멀리 가요. 명중하면 상대 자리를 차지하고 턴이 끝나고, 빗나가면 내 묶음이 대기로 돌아가요.", "#A7F3CE");
            AddYutRecruit(room, game);
            AddButton("이번 알까기 넘기기", () => YutPlay(room, new() { Type = "skipFlick" }));
            return;
        }
        if (game.Pending.Count > 0)
        {
            var results = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            foreach (var r in game.Pending)
            {
                var chip = new Button { Content = $"{JeungYut.Label(r.Value)} {(r.Value < 0 ? "−1" : r.Value.ToString())}", Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(0, 0, 4, 0), IsEnabled = mine, Tag = "result:" + r.Id };
                if (mine && r.Id == yutSelectedResult) chip.Style = (Style)FindResource("Primary");
                var id = r.Id;
                chip.Click += (_, _) => { if (!busy) { yutSelectedResult = id; DrawYutRoom(); } };
                results.Children.Add(chip);
            }
            DialogContent.Children.Add(results);
        }
        if (!mine)
        {
            YutHint($"{p.Name}님의 다음 수를 기다리고 있어요."); return;
        }
        var choice = JeungYut.Has(game, game.Active, "choice");
        if (game.Throws > 0)
        {
            if (choice)
            {
                var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-2, 0, -2, 0) };
                foreach (var (value, text) in new[] { (1, "도 · 1칸"), (2, "개 · 2칸") })
                {
                    var b = AddButton(text, () => YutPlay(room, new() { Type = "roll", Value = value }), true);
                    DialogContent.Children.Remove(b); b.Margin = new Thickness(2, 3, 2, 3); row.Children.Add(b);
                }
                DialogContent.Children.Add(row);
            }
            else AddButton("윷 던지기  ↗", () => YutPlay(room, new() { Type = "roll" }), true);
            if (game.Pending.Count > 0) YutHint($"추가 던지기 {game.Throws}회 · 결과를 모으거나 먼저 이동할 수 있어요.");
        }
        var selected = game.Pending.FirstOrDefault(r => r.Id == yutSelectedResult);
        if (selected is not null && JeungYut.Has(game, game.Active, "reroll") && !p.Rerolled && selected.Value < 4)
        {
            if (choice)
            {
                AddButton("⟳ 선택한 결과를 도로 변경", () => YutPlay(room, new() { Type = "reroll", Result = selected.Id, Value = 1 }));
                AddButton("⟳ 선택한 결과를 개로 변경", () => YutPlay(room, new() { Type = "reroll", Result = selected.Id, Value = 2 }));
            }
            else AddButton("⟳ 선택한 결과 다시 던지기", () => YutPlay(room, new() { Type = "reroll", Result = selected.Id }));
        }
        if (selected is not null)
        {
            if (JeungYut.Has(game, game.Active, "stutter"))
                YutHint("“성어말?” 이동 확정 후 15%씩 +1·−1칸 더듬어요. 표시는 예정 목적지예요.", "#F4C59D");
            // Moves are made on the board: pick a piece (a circle on my name plate or a piece on the board), then its ✓ destination.
            var reachable = yutSelectedToken is int pick && JeungYut.LegalMoves(game).Any(m => m.Result == selected.Id && YutMovesPiece(p.Tokens, m, pick));
            YutHint(yutSelectedToken is not int chosen ? "움직일 말을 고르세요 · 말판 아래 내 색깔 동그라미(대기 말은 새로 출발)나 말판의 내 말을 누른 뒤, 말판의 ✓ 목적지를 누르면 이동해요."
                : reachable ? $"{chosen + 1}번 말 선택 · 말판에 표시된 ✓ 목적지를 누르면 이동해요. 다른 말을 누르면 바꿀 수 있어요."
                : $"{chosen + 1}번 말은 이 결과로 움직일 수 없어요. 다른 말이나 결과를 고르세요.");
        }
        AddYutSkills(room, game);
        AddYutRecruit(room, game);
    }
    // The shared draft: everyone's progress and my own offers (or jinx targets) while I still have to pick.
    private void AddYutDraft(JeungYutRoom room, JeungYutState game)
    {
        var seat = room.IndexOf(userId!); var entry = seat >= 0 ? game.Draft?[seat] : null; var me = seat >= 0 ? game.Players[seat] : null;
        AddText($"모두 증강을 고르는 중 · 모두 고르면 {game.Players[game.Active].Name}님의 차례로 이어져요.", 11.5, "#A7F3CE", 0, 2, true);
        var status = string.Join("\n", game.Draft!.Select((x, i) => x is null ? null
            : $"{game.Players[i].Name} · {(x.Done ? "선택 완료 ✓" : x.Stage == "jinx" ? "징크스 대상 고르는 중…" : "고르는 중…")}").Where(x => x is not null));
        AddText(status, 10.5, "#C9D6CF", 0, 6);
        if (entry is not { Done: false } || me is null) { YutHint("다른 플레이어가 고르기를 기다리고 있어요."); return; }
        if (entry.Stage == "jinx") { AddYutJinxTargets(room, game, seat); return; }
        AddText($"전략이 바뀌는 순간 · {JeungYut.DraftsOf(me) + 1}/3 증강. 하나를 고르세요.", 11.5, "#A7F3CE", 0, 4, true);
        AddYutOffers(room, entry.Offers, entry.Rerolls);
    }
    private void AddYutOffers(JeungYutRoom room, List<string> offers, int rerolls)
    {
        foreach (var id in offers)
        {
            var a = JeungYut.AugmentOf(id);
            var card = new StackPanel();
            card.Children.Add(new TextBlock { Text = $"{a.Icon}  {a.Name}", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = YutTierBrush(a.Tier) });
            card.Children.Add(new TextBlock { Text = $"{YutTierName(a.Tier)} / {a.Kind}", FontSize = 9.5, Foreground = Theme.Paint("#91AB9C"), Margin = new Thickness(0, 1, 0, 2) });
            card.Children.Add(new TextBlock { Text = a.Desc, FontSize = 10.5, TextWrapping = TextWrapping.Wrap });
            var button = AddButton(a.Name, () => YutPlay(room, new() { Type = "augment", Id = id }));
            button.Content = card; button.Tag = "augment:" + id; button.HorizontalContentAlignment = HorizontalAlignment.Left;
            System.Windows.Automation.AutomationProperties.SetName(button, a.Name);
        }
        AddButton($"⟳ 다시 제안받기 ({rerolls}/1)", () => YutPlay(room, new() { Type = "draftReroll" })).IsEnabled = rerolls > 0;
    }
    private void AddYutJinxTargets(JeungYutRoom room, JeungYutState game, int seat)
    {
        AddText("☁ 징크스를 걸 상대는? 지목한 상대는 다음 3턴 동안 윷·모가 나오면 걸로 바뀝니다.", 11.5, "#D5B2FF", 0, 4, true);
        for (var i = 0; i < game.Players.Count; i++)
        {
            if (i == seat) continue;
            var target = i;
            AddButton($"{game.Players[i].Name}에게 징크스 →", () => YutPlay(room, new() { Type = "jinx", Target = target }), true);
        }
    }
    // The augment skills I can use now: traps, copying, the quake, swapping places and every one-shot skill.
    private void AddYutSkills(JeungYutRoom room, JeungYutState game)
    {
        var p = game.Players[game.Active];
        string GroupName(string node) => string.Join("·", p.Tokens.Where(t => JeungYut.Position(t) == node).Select(t => t.Id + 1)) + "번 말";
        void Header(string text, string hint) => AddText(text + (hint.Length > 0 ? " · " + hint : ""), 10.5, "#FFE29A", 4, 2);
        void Skill(string text, JeungYutAction action) => AddButton(text, () => YutPlay(room, action)).Tag = "skill:" + action.Type;
        var traps = JeungYut.TrapOptions(game);
        if (traps.Count > 0)
        {
            Header("⚠ 밤길 조심해", "내 말이 선 칸에 덫을 놓아요. 상대가 그 칸에 멈추면 대기로 돌아가요.");
            foreach (var node in traps) Skill($"{GroupName(node)} 자리에 덫 놓기", new() { Type = "trap", Node = node });
        }
        if (JeungYut.CopyOption(game) is { } copy)
        {
            Header("⧉ 따라쟁이", $"{game.Players[copy.From].Name}님의 마지막 결과를 그대로 가져와요. 추가 던지기는 없어요.");
            Skill($"{JeungYut.Label(copy.Value)} 따라 하기 ({p.Copies}/3회)", new() { Type = "copy" });
        }
        if (JeungYut.QuakeReady(game))
        {
            Header("≋ 지진났다", "판 위의 모든 말이 1칸씩 뒤로! 판당 한 번이에요.");
            Skill("지진 일으키기", new() { Type = "quake" });
        }
        if (JeungYut.SwapReady(game))
        {
            var targets = JeungYut.SwapTargets(game, yutSelectedToken);
            Header("⇄ 자리 바꿔줘", targets.Count > 0 ? "바꿀 상대 말을 고르세요. 바꾸면 턴이 끝나요." : "판 위의 내 말을 먼저 고르면 바꿀 상대 말이 나와요.");
            foreach (var x in targets)
                Skill($"{game.Players[x.Owner].Name} {(x.Count > 1 ? $"{x.Count}개 묶음" : $"{x.Token + 1}번 말")} · {JeungYut.SquareLabel(x.Node)}",
                    new() { Type = "swap", Token = yutSelectedToken, Owner = x.Owner, Target = x.Token });
        }
        foreach (var group in JeungYut.SkillActions(game, yutSelectedToken).GroupBy(o => o.Id))
        {
            var a = JeungYut.AugmentOf(group.Key);
            var waiting = group.FirstOrDefault(o => o.Action is null);
            Header($"{a.Icon} {a.Name}", waiting?.Label ?? "");
            foreach (var option in group) if (option.Action is { } action) Skill(option.Label, action);
        }
    }
    // Whether the move carries the picked piece: its whole stack on the board, or exactly that piece from home.
    private static bool YutMovesPiece(List<JeungYutToken> tokens, JeungYutMove m, int? pick)
    {
        if (pick is not int id) return true;
        var at = JeungYut.Position(tokens[id]);
        return at == JeungYut.Home ? m.Token == id : JeungYut.Position(tokens[m.Token]) == at;
    }
    private void AddYutRecruit(JeungYutRoom room, JeungYutState game)
    {
        var options = JeungYut.RecruitOptions(game);
        if (options.Count == 0) return;
        AddText("♙ 뒹학 사람좀 모아봐 · 완주 2개! 창고 말을 업고 이번 턴을 끝낼 수 있어요. 남은 이동과 추가 던지기는 사라져요.", 10.5, "#FFE29A", 4, 2);
        foreach (var o in options)
            AddButton($"{o.Reserve + 1}번 → {o.Target + 1}번에 업고 턴 종료", () => YutPlay(room, new() { Type = "recruit", Reserve = o.Reserve, Target = o.Target }));
    }
    // As many sticks as the thrower holds (등가교환 3 · 짐덩이와 복덩이 5 · 과유불급 6). 모 shows every stick round and 과유불급's 꽝 every stick flat.
    private static (int Count, int Flat) YutSticks(JeungYutState game, JeungYutRoll roll, int value)
    {
        var count = game.Players[roll.Owner].Sticks ?? 4;
        return (count, value switch { -1 => 1, 5 => 0, 0 => count, _ => Math.Min(value, count) });
    }
    // 이도류 lands two results from one throw; both are shown, side by side.
    private static List<int> YutRollValues(JeungYutRoll roll) => roll.Second is int second ? [roll.Value, second] : [roll.Value];
    private static string YutRollLabel(JeungYutRoll roll) => string.Join(" + ", YutRollValues(roll).Select(JeungYut.Label)) + "!";
    private static string YutRollMoves(JeungYutRoll roll) => string.Join(" · ", YutRollValues(roll).Select(v => v < 0 ? "뒤로 1칸" : $"{v}칸"));
    // The thrower's sticks with the result: flat faces up count the move, a marked flat stick alone is 빽도.
    private void AddYutThrow(JeungYutState game, JeungYutRoll roll)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        foreach (var (value, set) in YutRollValues(roll).Select((v, k) => (v, k)))
        {
            var (count, flat) = YutSticks(game, roll, value);
            for (var i = 0; i < count; i++)
            {
                var stick = new Border { Width = 9, Height = 30, CornerRadius = new CornerRadius(4), Margin = new Thickness(set > 0 && i == 0 ? 10 : 0, 0, 3, 0), BorderThickness = new Thickness(1),
                    BorderBrush = Theme.Paint("#B88A3E"), Background = Theme.Paint(i < flat ? "#F7F7F2" : "#5B4220") };
                if (value == -1 && i == 0)
                    stick.Child = new Ellipse { Width = 5, Height = 5, Fill = Theme.Paint("#E5484D"), VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(stick);
            }
        }
        var text = new StackPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = YutRollLabel(roll), FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Theme.Paint("#FFE29A") });
        text.Children.Add(new TextBlock { Text = $"{game.Players[roll.Owner].Name} · {(roll.Reroll ? "다시 던진 결과" : "던진 결과")} · {YutRollMoves(roll)}" +
            (roll.Extra > 0 ? $" · {roll.Extra}번 더 던져요!" : ""), FontSize = 10.5, Foreground = Theme.Paint("#C9D6CF"), TextWrapping = TextWrapping.Wrap });
        row.Children.Add(text);
        DialogContent.Children.Add(new Border { Name = "YutThrow", Child = row });
    }
    private void AddYutLog(JeungYutState game)
    {
        var lines = game.Log.Take(5).Select((text, i) => (i == 0 ? "↳ " : "   ") + text);
        DialogContent.Children.Add(new Border
        {
            Child = new TextBlock { Text = string.Join("\n", lines), FontSize = 10, Foreground = Theme.Paint("#91AB9C"), TextWrapping = TextWrapping.Wrap },
            Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 4, 0, 4), CornerRadius = new CornerRadius(6), Background = Theme.Paint("#0F1A16"),
        });
    }
    private static string YutAugmentStatus(JeungYutPlayer p, string id) => id switch
    {
        "dopamine" => JeungYut.DopamineTurnsLeft(p) is > 0 and var buff ? $"+1칸 {buff}턴 · 이후 −1칸 {JeungYut.DopamineDebuffTurnsLeft(p)}턴"
            : JeungYut.DopamineDebuffTurnsLeft(p) is > 0 and var debuff ? $"−1칸 · {debuff}턴 남음" : "후유증 종료 · 정상 이동",
        "aunt" => $"잡힘 면역 {p.Immunity}/3회",
        "recruit" => p.RecruitUsed ? "판당 1회 · 사용 완료" : "판당 1회 · 미사용",
        "shield" => $"호신부 {p.Shields}/2회",
        "copy" => $"따라하기 {p.Copies}/3회",
        "insurance" => $"보험 {p.Insurance}/2회",
        "swap" => p.SwapUsed ? "판당 1회 · 사용 완료" : "판당 1회 · 완주가 뒤질 때",
        "quake" => p.QuakeUsed ? "판당 1회 · 사용 완료" : "판당 1회 · 미사용",
        "trap" => "3의 배수 턴마다 덫 · 최대 2개",
        "garlic" => $"마늘 {4 - (p.Garlic?.Count ?? 4)}/4개",
        "kim" => p.KimDoneTurn is int done ? (done <= p.KimUntil ? "김첨지 완주!" : "김첨지 시간 초과") : p.KimToken is int kim ? $"{kim + 1}번 말 · {p.KimUntil}번째 턴까지 완주" : "",
        "trade" or "bundle" or "excess" => $"말 {p.Tokens.Count}개 · 윷가락 {p.Sticks ?? 4}개",
        "domain" => p.Domain is { } d ? $"{d.Token + 1}번 말 · {d.Until}번째 턴 시작까지 그 자리에서 버티면 승리 (지금 {p.Turn}번째 턴)"
            : JeungYut.Uses(p, "domain") > 0 ? "판당 1회 · 내 차례에 말판의 내 말을 고른 뒤 사용" : "사용함 · 영역이 깨졌어요",
        _ when p.Uses.TryGetValue(id, out var left) => $"{left}회 남음",
        "cult" => $"의식 코인 {p.Coins}/12",
        "coup" => $"잡은 말 {p.CoupKills}/4",
        "lonely" => $"{p.CaughtBy.Count}명에게 잡힘",
        "score" => $"악보 {new[] { -1, 1, 2, 3, 4, 5 }.Count(p.Thrown.Contains)}/6",
        "fisher" => $"다음 차례 개 {p.FishBonus} · {p.FishCount}/2",
        "vanguard" when p.Vanguard is int v => $"선봉장 {v + 1}번 말",
        "marathon" when p.Marathon is int m => $"마라토너 {m + 1}번 말",
        "chalice" => p.ChaliceTurn == p.Turn ? "이번 차례에 마심 · 모 조심!" : "차례마다 1회",
        _ => "",
    };
    // An augment as its icon alone; pressing it opens a small window with the name, the description and how it stands now.
    private Button YutAugmentIcon(JeungYutPlayer player, string id)
    {
        var a = JeungYut.AugmentOf(id);
        var icon = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(6), Background = Theme.Paint("#22302A"), BorderBrush = YutTierBrush(a.Tier), BorderThickness = new Thickness(1),
            Child = new TextBlock { Text = a.Icon, FontSize = 14, Foreground = YutTierBrush(a.Tier), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var button = new Button
        {
            Content = icon, Margin = new Thickness(0, 0, 3, 3), Cursor = Cursors.Hand, Tag = "aug-info:" + id, ToolTip = a.Name,
            Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) },
        };
        System.Windows.Automation.AutomationProperties.SetName(button, a.Name);
        button.Click += (_, _) => ShowYutAugmentInfo(button, player, a);
        return button;
    }
    private void ShowYutAugmentInfo(FrameworkElement anchor, JeungYutPlayer player, JeungYutAugment a)
    {
        yutAugmentInfo?.SetCurrentValue(System.Windows.Controls.Primitives.Popup.IsOpenProperty, false);
        var status = YutAugmentStatus(player, a.Id);
        var card = new StackPanel { MaxWidth = 260 };
        card.Children.Add(new TextBlock { Text = $"{a.Icon}  {a.Name}", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = YutTierBrush(a.Tier), TextWrapping = TextWrapping.Wrap });
        card.Children.Add(new TextBlock { Text = $"{YutTierName(a.Tier)} / {a.Kind} · {player.Name}", FontSize = 9.5, Foreground = Theme.Paint("#91AB9C"), Margin = new Thickness(0, 1, 0, 4) });
        card.Children.Add(new TextBlock { Text = a.Desc, FontSize = 11, Foreground = Theme.Paint("#EDF4F0"), TextWrapping = TextWrapping.Wrap });
        if (status.Length > 0) card.Children.Add(new TextBlock { Text = "지금: " + status, FontSize = 10.5, Foreground = Theme.Paint("#FFE29A"), Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap });
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true,
            Child = new Border { Child = card, Padding = new Thickness(12, 9, 12, 10), CornerRadius = new CornerRadius(10), Background = Theme.Paint("#F2101B17"),
                BorderBrush = YutTierBrush(a.Tier), BorderThickness = new Thickness(1) },
        };
        // Pressing the window itself closes it too.
        popup.Child.MouseLeftButtonDown += (_, _) => popup.IsOpen = false;
        yutAugmentInfo = popup; popup.IsOpen = true;
    }
    // Name plate: the player's color and name, and their augments as icons.
    private Border YutPlate(JeungYutRoom room, int seat)
    {
        var seatInfo = seat < room.Players.Count ? room.Players[seat] : null;
        var game = room.Game;
        var player = seatInfo is not null && game is not null ? game.Players[seat] : null;
        var current = seatInfo is not null && seatInfo.Id == room.CurrentPlayerId;
        var winner = seatInfo is not null && room.Winners.Contains(seatInfo.Id);
        var body = new StackPanel();
        var head = new DockPanel();
        if (seatInfo is not null)
        {
            var dot = new Ellipse { Width = 11, Height = 11, Fill = Theme.Paint(YutPieceFill[seat]), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(dot);
        }
        head.Children.Add(new TextBlock { Text = seatInfo is null ? "빈 자리" : $"{(current ? "▶ " : winner ? "★ " : "")}{seatInfo.Id}{(seatInfo.Id == userId ? " (나)" : "")}",
            FontSize = 11.5, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = seatInfo?.Id,
            Foreground = seatInfo is null ? Theme.Paint("#6F8579") : Theme.Paint(YutInk[seat]) });
        body.Children.Add(head);
        // Before the game the plate tells who is ready; during it the plate shows only the augments, as icons that open their description.
        if (player is null)
            body.Children.Add(new TextBlock { Text = seatInfo is null ? "참가 대기" : seatInfo.Ready ? "준비 완료 ✓" : "준비 대기", FontSize = 10,
                Foreground = Theme.Paint(seatInfo is null ? "#6F8579" : "#C9D6CF"), TextWrapping = TextWrapping.Wrap });
        else if (player.Augments.Count > 0)
        {
            var augments = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) };
            foreach (var id in player.Augments) augments.Children.Add(YutAugmentIcon(player, id));
            body.Children.Add(augments);
        }
        return new Border
        {
            Child = body, CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 4, 8, 5), Margin = new Thickness(0, 0, 0, 4),
            Background = Theme.Paint(current ? "#31583F" : "#0F1A16"), BorderThickness = new Thickness(current || winner ? 1.5 : 1),
            BorderBrush = current || winner ? Theme.Paint(YutInk[seat]) : Theme.Paint("#2B3C32"),
        };
    }
    // Every piece of a player as a circle in their color, like the web's player cards: filled while waiting, hollow on the board, ✓ when finished.
    // On my turn I pick the piece to move here — a waiting one starts fresh, one on the board brings its stack — then its ✓ on the board.
    private StackPanel YutTray(JeungYutRoom room, int seat, JeungYutPlayer player)
    {
        var game = room.Game!;
        var pickable = room.Status == JeungYutStatus.Playing && game.Active == seat && room.Players[seat].Id == userId && game.Phase is JeungYut.Roll or JeungYut.Move;
        var pickedAt = pickable && yutSelectedToken is int pick ? player.Tokens.FirstOrDefault(t => t.Id == pick) : null;
        var tray = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 10, 4) };
        foreach (var t in player.Tokens)
        {
            var at = JeungYut.Position(t); var home = at == JeungYut.Home;
            var picked = pickedAt is not null && (pickedAt == t || !home && JeungYut.Position(pickedAt) == at);
            var dot = new Grid { Width = 20, Height = 20, Margin = new Thickness(0, 0, 2, 0), Tag = $"tray:{seat}:{t.Id}",
                ToolTip = $"{t.Id + 1}번 말 · {(t.Done ? "완주" : home ? "대기 · 새로 출발" : "말판 · " + JeungYut.SquareLabel(at))}" };
            dot.Children.Add(new Ellipse { Fill = Theme.Paint(home ? YutPieceFill[seat] : t.Done ? "#22302A" : "#0F1A16"),
                Stroke = picked ? new SolidColorBrush(Color.FromRgb(255, 236, 140)) : Theme.Paint(YutPieceFill[seat]), StrokeThickness = picked ? 3 : 2 });
            dot.Children.Add(new TextBlock { Text = t.Done ? "✓" : (t.Id + 1).ToString(), FontSize = 10.5, FontWeight = FontWeights.Bold,
                Foreground = home ? Brushes.White : Theme.Paint(YutInk[seat]), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            if (pickable && !t.Done)
            {
                var id = t.Id; dot.Cursor = Cursors.Hand;
                dot.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true; if (busy || YutAnimating) return;
                    yutSelectedToken = picked ? null : id; DrawYutRoom();
                };
            }
            tray.Children.Add(dot);
        }
        return tray;
    }
    // The 29-point board in the web's 640 × 640 coordinates, scaled down. Pieces of the player to move can be picked,
    // the picked piece's destinations can be clicked, and in a flick turn a piece can be pulled back and released.
    private FrameworkElement YutBoard(JeungYutRoom room, JeungYutState game, bool mine)
    {
        var canvas = new Canvas { Width = JeungYut.BoardSize, Height = JeungYut.BoardSize, Background = Brushes.Transparent, ClipToBounds = true };
        static Brush Fixed(byte r, byte g, byte b, byte a = 255) { var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b)); brush.Freeze(); return brush; }
        void Place(FrameworkElement element, double x, double y)
        {
            Canvas.SetLeft(element, x - element.Width / 2); Canvas.SetTop(element, y - element.Height / 2); canvas.Children.Add(element);
        }
        Place(new Rectangle { Width = 600, Height = 600, RadiusX = 28, RadiusY = 28, Fill = Theme.Paint("#18261F"), Stroke = Theme.Paint("#3B5044"), StrokeThickness = 6 }, 320, 320);
        foreach (var line in JeungYut.Lines)
            canvas.Children.Add(new Polyline { Points = new PointCollection(line.Select(n => new Point(JeungYut.Nodes[n].X, JeungYut.Nodes[n].Y))),
                Stroke = Theme.Paint("#4F6A5C"), StrokeThickness = 5, Opacity = line.Contains("c") ? .55 : .8 });
        foreach (var (id, n) in JeungYut.Nodes)
        {
            var special = id is "o0" or "o5" or "o10" or "o15" or "c";
            Place(new Ellipse { Width = special ? 46 : 30, Height = special ? 46 : 30, Fill = Theme.Paint("#22302A"), Stroke = Theme.Paint("#6F8579"), StrokeThickness = special ? 5 : 4 }, n.X, n.Y);
        }
        var startLabel = new TextBlock { Text = "출발 / 도착", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Theme.Paint("#91AB9C") };
        Canvas.SetLeft(startLabel, 470); Canvas.SetTop(startLabel, 590); canvas.Children.Add(startLabel);
        if (game.Flick is { } shot)
            canvas.Children.Add(new Line { X1 = shot.FromX, Y1 = shot.FromY, X2 = shot.ToX, Y2 = shot.ToY, Stroke = Theme.Paint("#E5484D"),
                StrokeThickness = 5, StrokeDashArray = [2, 1.5], IsHitTestVisible = false });
        AddYutMarks(canvas, game, Place);
        var phase = game.Phase;
        // A piece can be picked whenever I may act: for its moves, and for skills aimed at a piece on the board.
        var picking = mine && phase is JeungYut.Roll or JeungYut.Move;
        var flicking = mine && phase == JeungYut.FlickPhase;
        for (var owner = 0; owner < game.Players.Count; owner++)
        {
            foreach (var stack in game.Players[owner].Tokens.Where(t => JeungYut.OnBoard(JeungYut.Position(t))).GroupBy(JeungYut.Position))
            {
                // A stack still flying or hopping there is drawn by the animation instead.
                if (YutHiddenStack(owner, stack.Key)) continue;
                var tokens = stack.ToList(); var n = JeungYut.Nodes[stack.Key];
                var lead = tokens[0].Id;
                // A held group (잠깐! · 영역 전개) can still be picked for a skill, but not flicked.
                var held = tokens.Any(t => JeungYut.IsFrozen(game.Players[owner], t));
                var isMine = owner == game.Active && (picking || flicking && !held);
                var selected = isMine && yutSelectedToken is int pick && tokens.Any(t => t.Id == pick);
                var piece = new Grid { Width = 72, Height = 72, Tag = $"piece:{owner}:{lead}",
                    ToolTip = $"{room.Players[owner].Id} · {string.Join("·", tokens.Select(t => t.Id + 1))}번 말{(tokens.Count > 1 ? $" ({tokens.Count}개 업힘)" : "")}" };
                if (selected) piece.Children.Add(new Ellipse { Width = 70, Height = 70, Stroke = Fixed(255, 236, 140), StrokeThickness = 7 });
                // Rings for a shield, a soul inside and a piece held in place.
                if (tokens.Any(t => t.Soul)) piece.Children.Add(new Ellipse { Width = 72, Height = 72, Stroke = Theme.Paint("#8B5CF6"), StrokeThickness = 4, StrokeDashArray = [1.5, 2] });
                if (tokens.Any(t => t.Shielded)) piece.Children.Add(new Ellipse { Width = 66, Height = 66, Stroke = Theme.Paint("#D99A00"), StrokeThickness = 5 });
                if (held) piece.Children.Add(new Ellipse { Width = 58, Height = 58, Stroke = Fixed(191, 230, 245), StrokeThickness = 5, StrokeDashArray = [1, 1.2] });
                if (tokens.Count > 1) piece.Children.Add(new Ellipse { Width = 62, Height = 62, Stroke = Theme.Paint(YutPieceFill[owner]), StrokeThickness = 4 });
                piece.Children.Add(new Ellipse { Width = 52, Height = 52, Fill = Theme.Paint(YutPieceFill[owner]), Stroke = Brushes.White, StrokeThickness = 4 });
                piece.Children.Add(new TextBlock { Text = tokens.Count > 1 ? $"×{tokens.Count}" : (lead + 1).ToString(), FontSize = 26, FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                if (isMine)
                {
                    piece.Cursor = flicking ? Cursors.SizeAll : Cursors.Hand;
                    if (picking)
                        piece.MouseLeftButtonDown += (_, e) =>
                        {
                            e.Handled = true; if (busy) return;
                            yutSelectedToken = selected ? null : lead; DrawYutRoom();
                        };
                    else AttachYutFlick(room, canvas, piece, lead, n);
                }
                Place(piece, n.X, n.Y);
            }
        }
        if (picking && yutSelectedToken is int chosen && game.Pending.FirstOrDefault(r => r.Id == yutSelectedResult) is { } result)
        {
            var tokens = game.Players[game.Active].Tokens;
            foreach (var m in JeungYut.LegalMoves(game).Where(m => m.Result == result.Id && YutMovesPiece(tokens, m, chosen)))
            {
                var spot = JeungYut.Nodes.TryGetValue(m.To, out var node) ? node : m.To == JeungYut.Finish ? (600.0, 600.0) : (600.0, 530.0);
                var mark = new Grid { Width = 60, Height = 60, Cursor = Cursors.Hand, Tag = m, ToolTip = $"{YutRouteName(m.Route)} {(m.Steps == -1 ? "뒤로 1" : m.Steps.ToString())}칸 → {YutPlaceName(m.To)}" };
                mark.Children.Add(new Ellipse { Fill = Fixed(52, 199, 89, 150), Stroke = Fixed(167, 243, 206), StrokeThickness = 4 });
                mark.Children.Add(new TextBlock { Text = m.To == JeungYut.Finish ? "⚑" : m.To == JeungYut.Home ? "↩" : "✓", FontSize = 28, FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                var move = m;
                mark.MouseLeftButtonDown += (_, e) => { e.Handled = true; YutPlay(room, new() { Type = "move", Token = move.Token, Result = move.Result, Route = move.Route }); };
                Place(mark, spot.Item1, spot.Item2);
            }
        }
        AddYutBoardAnimations(canvas);
        var view = new Viewbox { Child = canvas, Width = YutBoardSide, Height = YutBoardSide };
        return new Border { Name = "YutBoard", Child = view, VerticalAlignment = VerticalAlignment.Top };
    }
    // What augments left on the board: traps and party squares, poop, garlic, sniper sights, the reaper and bonfires.
    private static void AddYutMarks(Canvas canvas, JeungYutState game, Action<FrameworkElement, double, double> place)
    {
        void Symbol(string text, string color, (double X, double Y) at, double dx, double dy) =>
            place(new TextBlock { Text = text, FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Theme.Paint(color), Width = 44, Height = 44,
                TextAlignment = TextAlignment.Center, IsHitTestVisible = false }, at.X + dx, at.Y + dy);
        void Ring(string color, (double X, double Y) at, double size, DoubleCollection dash) =>
            place(new Ellipse { Width = size, Height = size, Stroke = Theme.Paint(color), StrokeThickness = 4, StrokeDashArray = dash, IsHitTestVisible = false }, at.X, at.Y);
        foreach (var trap in game.Traps)
        {
            var at = JeungYut.Nodes[trap.Node];
            if (trap.Kind == "poop") { Symbol("◉", "#A47148", at, -24, -24); continue; }
            var color = trap.Kind == "reward" ? "#D99A00" : YutPieceFill[trap.Owner];
            Ring(color, at, 60, trap.Kind == "reward" ? [.5, 1.2] : [1.5, 1.2]);
            Symbol(trap.Kind == "reward" ? "★" : "⚠", trap.Kind == "reward" ? "#D99A00" : "#E5484D", at, 24, -24);
        }
        for (var owner = 0; owner < game.Players.Count; owner++)
        {
            foreach (var node in game.Players[owner].Garlic ?? []) Symbol("❦", YutPieceFill[owner], JeungYut.Nodes[node], -24, -24);
            if (game.Players[owner].Bonfire is { } fire) Symbol("♨", "#F0A35A", JeungYut.Nodes[fire.Node], -24, 24);
        }
        foreach (var shot in game.Snipes)
        {
            var at = JeungYut.Nodes[shot.Node];
            Ring("#E5484D", at, 70, [2.5, 1.5]); Symbol("⌖", "#E5484D", at, 0, -40);
        }
        if (game.Reaper is { } reaper) Symbol("☠", "#EDF4F0", JeungYut.Nodes[reaper.Node], 24, 24);
    }
    // Press a piece, drag the opposite way of the shot and release: the pull length sets the power, like the web version.
    private void AttachYutFlick(JeungYutRoom room, Canvas canvas, FrameworkElement piece, int token, (double X, double Y) source)
    {
        var aim = new Line { Stroke = new SolidColorBrush(Color.FromRgb(196, 237, 137)), StrokeThickness = 6, StrokeDashArray = [2, 1], IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        var tether = new Line { Stroke = Brushes.White, StrokeThickness = 4, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        var power = new TextBlock { FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Brushes.White, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        Point? start = null;
        (double X, double Y) Pull(Point at) => (at.X - start!.Value.X, at.Y - start.Value.Y);
        void Hide() { start = null; aim.Visibility = tether.Visibility = power.Visibility = Visibility.Collapsed; }
        piece.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true; if (busy) return;
            if (aim.Parent is null) { canvas.Children.Add(tether); canvas.Children.Add(aim); canvas.Children.Add(power); }
            start = e.GetPosition(canvas); canvas.CaptureMouse();
        };
        canvas.MouseMove += (_, e) =>
        {
            if (start is null) return;
            var (pullX, pullY) = Pull(e.GetPosition(canvas));
            if (Math.Sqrt(pullX * pullX + pullY * pullY) < 1) return;
            var launch = JeungYut.FlickFromPull(pullX, pullY);
            var elastic = Math.Min(launch.Length, JeungYut.FlickMaxPull);
            aim.X1 = tether.X1 = source.X; aim.Y1 = tether.Y1 = source.Y;
            aim.X2 = source.X + launch.Dx * launch.Power; aim.Y2 = source.Y + launch.Dy * launch.Power;
            tether.X2 = source.X - launch.Dx * elastic; tether.Y2 = source.Y - launch.Dy * elastic;
            power.Text = $"파워 {Math.Round(launch.Power / JeungYut.FlickMaxTravel * 100)}%";
            Canvas.SetLeft(power, Math.Clamp(source.X - 60, 10, 500)); Canvas.SetTop(power, Math.Clamp(source.Y + 40, 10, 590));
            aim.Visibility = tether.Visibility = power.Visibility = Visibility.Visible;
        };
        canvas.MouseLeftButtonUp += (_, e) =>
        {
            if (start is null) return;
            var (pullX, pullY) = Pull(e.GetPosition(canvas));
            Hide(); canvas.ReleaseMouseCapture();
            if (Math.Sqrt(pullX * pullX + pullY * pullY) >= JeungYut.FlickMinPull)
                YutPlay(room, new() { Type = "flick", Token = token, PullX = pullX, PullY = pullY });
        };
        canvas.LostMouseCapture += (_, _) => Hide();
    }
}
