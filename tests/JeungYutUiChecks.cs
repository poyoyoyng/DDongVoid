using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DDongVoid;
using DDongVoid.Core;

internal static class JeungYutUiChecks
{
    [STAThread]
    private static void Main(string[] args)
    {
        var styles = System.Xml.Linq.XDocument.Load(Path.Combine(AppContext.BaseDirectory, "AppStyles.txt"));
        System.Xml.Linq.XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var dictionary = new System.Xml.Linq.XElement(ns + "ResourceDictionary",
            new System.Xml.Linq.XAttribute(System.Xml.Linq.XNamespace.Xmlns + "x", "http://schemas.microsoft.com/winfx/2006/xaml"),
            styles.Root!.Element(ns + "Application.Resources")!.Elements());
        var app = new Application { Resources = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(dictionary.ToString()) };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var host = new MainWindow(); var guest = new MainWindow();
        var root = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        var store = new JeungYutStore(root); Directory.CreateDirectory(root);
        void Assert(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("통과: " + message); }
        void Set(MainWindow w, string field, object? value) => typeof(MainWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(w, value);
        object? Get(MainWindow w, string field) => typeof(MainWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w);
        void Call(MainWindow w, string method) => typeof(MainWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(w, null);
        IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent is T item) yield return item;
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                foreach (var child in Find<T>(VisualTreeHelper.GetChild(parent, i))) yield return child;
        }
        void Layout(MainWindow w, double width = 480, double height = 740)
        {
            var body = (FrameworkElement)w.Content; body.Measure(new Size(width, height)); body.Arrange(new Rect(0, 0, width, height)); body.UpdateLayout();
        }
        void Wait(Func<bool> ready)
        {
            var watch = Stopwatch.StartNew();
            while (!ready() && watch.Elapsed.TotalSeconds < 10)
            {
                var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame); Thread.Sleep(5); Layout(host); Layout(guest);
            }
            if (!ready()) throw new Exception("화면 갱신 시간 초과");
        }
        bool Idle() => !(bool)Get(host, "busy")! && !(bool)Get(guest, "busy")!;
        JeungYutRoom Room(MainWindow w) => (JeungYutRoom)Get(w, "yutRoom")!;
        string Label(Button b) => b.Content is TextBlock t ? t.Text : b.Content as string ?? "";
        List<Button> Buttons(MainWindow w) => [.. Find<Button>((DependencyObject)w.Content)];
        void Press(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Tap(FrameworkElement e) => e.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        void Click(MainWindow w, string label) => Press(Buttons(w).Single(b => Label(b) == label));
        void Screenshot(MainWindow w, string suffix)
        {
            if (args.Length != 1) return;
            var body = (FrameworkElement)w.Content; var bitmap = new RenderTargetBitmap(480, 740, 96, 96, PixelFormats.Pbgra32); bitmap.Render(body);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.GetFullPath(args[0]).Replace(".png", suffix + ".png")); png.Save(file);
        }
        foreach (var w in new[] { host, guest }) { Set(w, "store", new LocalStore(root)); Set(w, "userId", w == host ? "p0" : "p1"); }
        try
        {
            Call(host, "ShowGameList"); Layout(host);
            var list = Find<System.Windows.Controls.Primitives.UniformGrid>((DependencyObject)host.Content).Single(p => p.Name == "GameList");
            var item = list.Children.Cast<Button>().SingleOrDefault(b => ((TextBlock)b.Content).Text == "증강윷놀이");
            Assert(item is not null, "게임 목록에 증강윷놀이 표시");
            Press(item!);
            Assert(Equals(Get(host, "panel"), "jeungyut-lobby"), "게임 목록에서 증강윷놀이 클릭으로 로비 진입");
            Layout(host); Click(host, "방 만들기"); Layout(host);
            Find<TextBox>((DependencyObject)host.Content).Single(t => t.Name == "YutRoomTitle").Text = "둘이서 윷";
            Click(host, "방 만들기"); Wait(() => Idle() && Equals(Get(host, "panel"), "jeungyut-room"));
            var id = Room(host).Id;
            Click(host, "준비 완료"); Wait(Idle);
            Assert(Room(host).Status == JeungYutStatus.Waiting, "혼자 준비하면 시작하지 않고 다른 참가자를 기다림");
            Call(guest, "ShowYutLobby"); Wait(() => Buttons(guest).Any(b => b.Tag is Guid g && g == id));
            Press(Buttons(guest).Single(b => b.Tag is Guid g && g == id));
            Wait(() => Idle() && Equals(Get(guest, "panel"), "jeungyut-room"));
            Click(guest, "준비 완료");
            Wait(() => Idle() && Room(host).Status == JeungYutStatus.Playing && Room(guest).Status == JeungYutStatus.Playing);
            MainWindow Current() => Room(host).CurrentPlayerId == "p0" ? host : guest;
            MainWindow Other() => Current() == host ? guest : host;
            Assert(Buttons(Other()).All(b => Label(b) != "윷 던지기  ↗") && Buttons(Current()).Any(b => Label(b) == "윷 던지기  ↗"), "차례인 사람에게만 던지기 버튼 표시");
            bool Animating(MainWindow w) => (bool)typeof(MainWindow).GetProperty("YutAnimating", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;
            bool Stage(MainWindow w) => Find<FrameworkElement>((DependencyObject)w.Content).Any(e => e.Name == "YutThrowStage");
            bool Hopping(MainWindow w) => Get(w, "yutMotion") is not null;
            var moved = false; bool sawStage = false, sawStageOther = false, sawHop = false;
            // Augments that cannot end the game or start a flick on their own, so the rest of the walk-through stays predictable.
            string[] calm = ["stride", "solo", "forward", "finish", "hunter", "comeback", "reroll", "shield", "aunt", "insurance", "friend", "treason", "jajinmori", "fisher"];
            // At least eight steps, and on until a move has hopped (a blocked capture moves nothing), up to a cap.
            for (var step = 0; step < 24 && (step < 8 || !sawHop || !sawStage || !sawStageOther); step++)
            {
                Wait(() => !Animating(host) && !Animating(guest));
                if (Room(host).Game!.Phase == JeungYut.DraftPhase)
                {
                    // Both screens pick at the same time, the one whose turn it is not first.
                    foreach (var dw in new[] { Other(), Current() })
                    {
                        Set(dw, "yutDrawn", null); Call(dw, "DrawYutRoom"); Layout(dw);
                        var offers = Buttons(dw).Where(b => b.Tag is string tag && tag.StartsWith("augment:")).ToList();
                        Assert(offers.Count == 3, "증강 선택 때 두 화면 모두 제안 3개 표시");
                        var choice = offers.FirstOrDefault(b => calm.Contains(((string)b.Tag).Split(':')[1])) ?? offers.First(b => (string)b.Tag != "augment:objection");
                        var picked = Room(dw).Revision; Press(choice);
                        Wait(() => Idle() && Room(host).Revision > picked && Room(guest).Revision > picked);
                    }
                    continue;
                }
                var w = Current(); Set(w, "yutDrawn", null); Call(w, "DrawYutRoom"); Layout(w);
                var game = Room(w).Game!; var buttons = Buttons(w);
                var revision = Room(w).Revision;
                var other = w == host ? guest : host;
                var moving = game.Phase is JeungYut.Roll or JeungYut.Move && game.Throws == 0;
                Assert(Find<Grid>((DependencyObject)w.Content).Count(g => g.Tag is string tag && tag.StartsWith("tray:")) == game.Players.Sum(p => p.Tokens.Count),
                    "말판 아래에 모든 말을 색깔별 동그라미로 표시");
                // The dialog drags the window from any empty spot, so the circles must sit inside the area it leaves to its own clicks.
                Assert(Find<Grid>((DependencyObject)w.Content).Where(g => g.Tag is string tag && tag.StartsWith("tray:")).All(g => Find<WrapPanel>((DependencyObject)w.Content).Single(p => p.Name == "YutTrays").IsAncestorOf(g)),
                    "말 동그라미는 창 끌기에 가로채이지 않는 영역에 있음");
                Button? button = null;
                if (moving)
                {
                    // No move buttons: pick a circle on my name plate, then the ✓ destination on the board.
                    Assert(buttons.All(b => b.Tag is not JeungYutMove), "말 이동 버튼 없음");
                    var m = JeungYut.LegalMoves(game).First();
                    Press(buttons.Single(b => Equals(b.Tag, "result:" + m.Result))); Layout(w);
                    Tap(Find<Grid>((DependencyObject)w.Content).Single(g => Equals(g.Tag, $"tray:{game.Active}:{m.Token}"))); Layout(w); Screenshot(w, "-pick");
                    var mark = Find<Grid>((DependencyObject)w.Content).First(g => g.Tag is JeungYutMove x && x.Result == m.Result && x.Route == m.Route && x.To == m.To);
                    Tap(mark); moved = true;
                }
                else
                {
                    button = game.Phase == JeungYut.Augment ? buttons.First(b => b.Tag is string tag && tag.StartsWith("augment:"))
                        : game.Phase == JeungYut.FlickPhase ? buttons.Single(b => Label(b) == "이번 알까기 넘기기")
                        : buttons.Single(b => Label(b) == "윷 던지기  ↗");
                    Press(button);
                }
                Wait(() => Idle() && Room(host).Revision > revision && Room(guest).Revision > revision);
                if (button is not null && Label(button) == "윷 던지기  ↗")
                {
                    if (!sawStage && Stage(w)) Screenshot(w, "-throw");
                    sawStage |= Animating(w) && Stage(w) && Buttons(w).All(b => Label(b) != "윷 던지기  ↗");
                    Wait(() => Animating(other) || Room(other).Game!.LastRoll is null); Layout(other); sawStageOther |= Stage(other);
                }
                if (moving) sawHop |= Hopping(w);
            }
            Wait(() => !Animating(host) && !Animating(guest) && !Hopping(host) && !Hopping(guest));
            Assert(sawStage && sawStageOther, "윷을 던지면 두 화면 모두 던지기 애니메이션을 보여 주고 그동안 버튼을 숨김");
            Assert(sawHop, "말을 옮기면 칸을 따라 이동하는 애니메이션");
            Assert(moved && Room(host).Revision == Room(guest).Revision && Room(host).Game!.Log.SequenceEqual(Room(guest).Game!.Log), "던지기·이동이 두 화면에 같은 판으로 갱신");
            var onBoard = Room(host).Game!.Players.SelectMany(p => p.Tokens).Count(t => JeungYut.OnBoard(JeungYut.Position(t)));
            Set(host, "yutDrawn", null); Call(host, "DrawYutRoom"); Layout(host);
            Assert(Find<Grid>((DependencyObject)host.Content).Count(g => g.Tag is string tag && tag.StartsWith("piece:")) > 0 == onBoard > 0, "판 위의 말을 말판에 표시");
            foreach (var transparent in new[] { true, false })
            {
                var preferences = Get(host, "preferences")!;
                preferences.GetType().GetProperty("Transparent")!.SetValue(preferences, transparent); Call(host, "ApplyAppearance");
                Set(host, "yutDrawn", null); Call(host, "DrawYutRoom"); Layout(host);
                var scroller = Find<ScrollViewer>((DependencyObject)host.Content).Single(s => ReferenceEquals(s.Content, host.FindName("DialogContent")));
                var viewport = Find<ScrollContentPresenter>(scroller).First();
                var board = Find<FrameworkElement>((DependencyObject)host.Content).Single(e => e.Name == "YutBoard");
                var boardBounds = board.TransformToAncestor(viewport).TransformBounds(new Rect(new Point(), board.RenderSize));
                Screenshot(host, transparent ? "-transparent" : "");
                Assert(boardBounds.Right <= viewport.ActualWidth + .5 && boardBounds.Bottom <= viewport.ActualHeight + .5,
                    $"기본 창 크기({(transparent ? "투명" : "일반")} 모드)에서 말판이 가로·세로로 잘리지 않음");
            }
            var between = typeof(MainWindow).GetMethod("YutMotionBetween", BindingFlags.Static | BindingFlags.NonPublic)!;
            var before = JeungYut.Create(["p0", "p1"], true, () => 0); var after = JsonSerializer.Deserialize<JeungYutState>(JsonSerializer.Serialize(before))!;
            before.Players[0].Tokens[0].Path = ["o1", "o2"]; before.Players[0].Tokens[1].Path = ["o1", "o2"]; before.Players[1].Tokens[0].Path = ["o1", "o2", "o3", "o4"];
            after.Players[0].Tokens[0].Path = ["o1", "o2", "o3", "o4"]; after.Players[0].Tokens[1].Path = ["o1", "o2", "o3", "o4"];
            var motion = between.Invoke(null, [before, after, 0.0])!;
            var hops = (System.Collections.IList)motion.GetType().GetProperty("Hops")!.GetValue(motion)!; var fades = (System.Collections.IList)motion.GetType().GetProperty("Fades")!.GetValue(motion)!;
            Assert(hops.Count == 1 && hops[0]!.ToString()!.Contains("×2") && fades.Count == 1, "업힌 두 말은 한 묶음으로 칸을 따라 이동하고 잡힌 말은 사라지는 애니메이션");
            var shotRoom = Room(host).Copy(); var shotGame = shotRoom.Game!; var shooter = shotGame.Active; var target = 1 - shooter;
            shotGame.Players[shooter].Tokens[0].Path = ["o1"]; shotGame.Revision += 1000;
            shotGame.Flick = new() { Id = shotGame.Revision, Owner = shooter, FromX = 560, FromY = 464, ToX = 560, ToY = 222, Hit = "o4", SourceNode = "o1",
                SourceTokens = [0], Victim = target, VictimTokens = [0], Outcome = "hit" };
            Set(host, "yutRoom", shotRoom); Set(host, "yutDrawn", null); Call(host, "DrawYutRoom"); Layout(host);
            Assert(Animating(host) && Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Text == "제대로 맞았다!"), "알까기 명중은 비행 애니메이션과 결과를 보여 줌");
            Wait(() => !Animating(host));
            // 어쩌라고아줌마: the attacker walks to the square, “어쩌라고!” pops up over it and in the controls, and the piece walks back.
            var shrugRoom = Room(host).Copy(); var shrugGame = shrugRoom.Game!; shrugGame.Flick = null; shrugGame.Revision += 2000;
            shrugGame.Players[0].Tokens[0].Path = ["o1", "o2"];
            shrugGame.Bounce = new() { Id = shrugGame.Revision, Owner = 0, Tokens = [0], Path = ["o2", "o3", "o4"], Text = "어쩌라고!" };
            Set(host, "yutRoom", shrugRoom); Set(host, "yutDrawn", null); Call(host, "DrawYutRoom"); Layout(host);
            Assert(Animating(host) && Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Name == "YutShout" && t.Text == "어쩌라고!") &&
                Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Name == "YutShrug") &&
                !Find<Grid>((DependencyObject)host.Content).Any(g => Equals(g.Tag, "piece:0:0")), "어쩌라고는 말판과 버튼 자리에 글씨를 띄우고 공격한 말이 갔다 돌아옴");
            Wait(() => Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Name == "YutShout" && t.Opacity > .99 && ((ScaleTransform)t.RenderTransform).ScaleX >= 1)); Screenshot(host, "-shrug");
            Wait(() => !Animating(host));
            Set(host, "yutDrawn", null); Call(host, "DrawYutRoom"); Layout(host);
            Assert(Find<Grid>((DependencyObject)host.Content).Any(g => Equals(g.Tag, "piece:0:0")), "어쩌라고 뒤 공격한 말은 원래 자리에 그대로");
            var draftRoom = Room(host).Copy(); var draftGame = draftRoom.Game!; draftGame.Flick = null; draftGame.Phase = JeungYut.DraftPhase;
            draftGame.Draft = [new() { Offers = ["tower", "trap", "dogs"] }, new() { Offers = ["line", "copy", "quake"], Done = true }];
            draftRoom.Deadline = null;
            draftGame.Traps = [new() { Node = "o7", Owner = 1 }, new() { Node = "o8", Owner = 0, Kind = "reward" }, new() { Node = "o9", Owner = 1, Kind = "poop" }];
            draftGame.Players[0].Garlic = ["o11"]; draftGame.Reaper = new() { Node = "c", Owner = 1 }; draftGame.Snipes = [new() { Node = "o12", Owner = 0 }];
            draftGame.Players[1].Augments = ["garlic", "shield"]; draftGame.Players[1].Shields = 1;
            draftGame.Players[1].Tokens[0].Path = ["o1", "o2"]; draftGame.Players[1].Tokens[0].Shielded = true; draftGame.Players[1].Tokens[0].Soul = true;
            Set(host, "yutRoom", draftRoom); Set(host, "yutDrawn", null); Call(host, "DrawYutRoom"); Layout(host); Screenshot(host, "-draft");
            var texts = Find<TextBlock>((DependencyObject)host.Content).Select(t => t.Text).ToList();
            Assert(Buttons(host).Count(b => b.Tag is string tag && tag.StartsWith("augment:")) == 3 && !texts.Any(t => t.StartsWith("⏱ ")) &&
                texts.Any(t => t.Contains("선택 완료 ✓")) && texts.Any(t => t == "⚠") && texts.Any(t => t == "❦") && texts.Any(t => t == "☠"),
                "증강 선택은 내 제안·모두의 진행 상황을 보여 주고(남은 시간 없음) 말판에 덫·마늘·사신을 표시");
            Assert(!texts.Any(t => t.Contains("번째 턴") && t.Contains("완주")) && !texts.Any(t => t.Contains("창고")), "이름표에 턴·완주·창고 숫자 없음");
            Press(Buttons(host).Single(b => Equals(b.Tag, "aug-info:shield")));
            var info = (System.Windows.Controls.Primitives.Popup)Get(host, "yutAugmentInfo")!;
            Assert(info.IsOpen && Find<TextBlock>(info.Child).Any(t => t.Text == JeungYut.AugmentOf("shield").Desc) && Find<TextBlock>(info.Child).Any(t => t.Text == "지금: 호신부 1/2회"),
                "이름표의 증강 그림을 누르면 설명과 현재 상태 창이 열림");
            info.IsOpen = false;
            Set(host, "yutRoom", store.Join(id, "p0")); Set(host, "yutPreviousGame", Room(host).Game); Set(host, "yutDrawn", null); Call(host, "DrawYutRoom");
            // 영역 전개 from the screen: pick my piece on the board, press the skill, and the room records the domain.
            var fileOptions = new JsonSerializerOptions { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
            var db = JsonSerializer.Deserialize<JeungYutDatabase>(File.ReadAllText(store.FilePath), fileOptions)!;
            var domainRoom = db.Rooms.Single(r => r.Id == id); var dg = domainRoom.Game!; var hostSeat = domainRoom.IndexOf("p0");
            dg.Active = hostSeat; dg.Phase = JeungYut.Roll; dg.Throws = 1; dg.Pending = []; dg.Draft = null; dg.Flick = null; dg.LastRoll = null;
            foreach (var pl in dg.Players) foreach (var t in pl.Tokens) { t.Path = []; t.Done = false; }
            dg.Players[hostSeat].Augments.Add("domain"); dg.Players[hostSeat].Uses["domain"] = 1; dg.Players[hostSeat].Tokens[0].Path = ["o1", "o2", "o3"];
            domainRoom.Revision += 10; dg.Revision += 10; File.WriteAllText(store.FilePath, JsonSerializer.Serialize(db, fileOptions));
            Set(host, "yutRoom", store.Join(id, "p0")); Set(host, "yutPreviousGame", Room(host).Game); Set(host, "yutDrawn", null); Call(host, "DrawYutRoom"); Layout(host);
            Wait(() => !Animating(host));
            Assert(Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Text.Contains("영역 전개") && t.Text.Contains("판 위의 내 말을 먼저 고르세요")), "영역 전개는 말을 고르라고 안내");
            Tap(Find<Grid>((DependencyObject)host.Content).Single(g => Equals(g.Tag, $"piece:{hostSeat}:0"))); Layout(host);
            var domainButton = Buttons(host).Single(b => Label(b) == "1번 말로 영역 전개");
            var domainRevision = Room(host).Revision; Press(domainButton);
            Wait(() => Idle() && Room(host).Revision > domainRevision);
            Assert(Room(host).Game!.Players[hostSeat].Domain is { Token: 0, Node: "o3" }, "말판에서 말을 고르고 영역 전개 버튼을 누르면 방에 기록");
            Layout(host); Press(Buttons(host).Single(b => Equals(b.Tag, "aug-info:domain")));
            var domainInfo = (System.Windows.Controls.Primitives.Popup)Get(host, "yutAugmentInfo")!;
            Assert(Find<TextBlock>(domainInfo.Child).Any(t => t.Text.StartsWith("지금: 1번 말 · ") && t.Text.Contains("버티면 승리")), "영역 전개 그림을 누르면 버티는 말과 승리 턴을 보여 줌");
            domainInfo.IsOpen = false;
            // The file was edited behind the guest's back, so its screen reads the room again before it resigns.
            Set(guest, "yutRoom", store.Join(id, "p1")); Set(guest, "yutPreviousGame", Room(guest).Game); Set(guest, "yutDrawn", null); Call(guest, "DrawYutRoom"); Layout(guest);
            Click(guest, "기권하기"); Layout(guest);
            Assert(Room(guest).Status == JeungYutStatus.Playing && Buttons(guest).Any(b => Label(b) == "정말 기권할까요?"), "기권은 한 번 더 눌러야 확정");
            Click(guest, "정말 기권할까요?");
            Wait(() => Idle() && Room(host).Status == JeungYutStatus.Finished && Room(guest).Status == JeungYutStatus.Finished);
            Assert(Room(host).Winners.SequenceEqual(["p0"]) && Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Text == "이겼어요!"), "2인전 기권하면 상대 승리");
            Assert(new GameResultStore(root).Rankings(GameResultStore.JeungYut).First().UserId == "p0", "증강윷놀이 승패를 랭킹에 기록");
            Click(host, "다시 하기"); Wait(Idle); Click(guest, "다시 하기");
            Wait(() => Idle() && Room(host).Status == JeungYutStatus.Playing && Room(guest).Status == JeungYutStatus.Playing && Room(host).Game!.Revision == 0);
            Assert(Room(host).Game!.Players.All(p => p.Tokens.All(t => JeungYut.Position(t) == JeungYut.Home)), "다시 하기로 새 판 시작");
            Click(host, "방 목록으로"); Wait(() => Equals(Get(host, "panel"), "jeungyut-lobby"));
            Assert(store.Rooms().Single().Status == JeungYutStatus.Playing, "목록 이동 후 게임 보존");
            Set(host, "yutRoomId", id); Set(host, "yutRoom", store.Join(id, "p0")); Call(host, "ShowYutRoom"); Layout(host);
            Click(host, "방 없애기");
            Wait(() => Idle() && Equals(Get(host, "panel"), "jeungyut-lobby") && Equals(Get(guest, "panel"), "jeungyut-lobby"));
            Assert(store.Rooms().Count == 0, "방장 삭제 시 두 화면 모두 목록 복귀");
            Click(host, "규칙 · 증강 도감"); Layout(host);
            Assert(Equals(Get(host, "panel"), "jeungyut-guide") && JeungYut.Augments.All(a => Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Text.EndsWith(a.Name))), "증강 도감에 76종 표시");
            // 짐덩이와 복덩이 throws five sticks, 등가교환 three and 과유불급 six: the result row and the throw stage draw the thrower's sticks.
            var sticksGame = JeungYut.Create(["a", "b"], true, () => 0); var dialog = (StackPanel)Get(host, "DialogContent")!;
            foreach (var (sticks, value, flat) in new[] { (5, 5, 0), (5, 3, 3), (3, 2, 2), (6, 0, 6) })
            {
                sticksGame.Players[0].Sticks = sticks; var roll = new JeungYutRoll { Owner = 0, Value = value };
                dialog.Children.Clear();
                typeof(MainWindow).GetMethod("AddYutThrow", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(host, [sticksGame, roll]);
                var row = (StackPanel)((Border)dialog.Children[0]).Child; var drawn = row.Children.OfType<Border>().ToList();
                Assert(drawn.Count == sticks && drawn.Count(b => ((SolidColorBrush)b.Background).Color == (Color)ColorConverter.ConvertFromString("#F7F7F2")) == flat,
                    $"윷가락 {sticks}개로 던진 결과({JeungYut.Label(value)})는 윷가락 {sticks}개, 평평한 면 {flat}개로 표시");
                dialog.Children.Clear();
                typeof(MainWindow).GetMethod("AddYutThrowStage", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(host, [sticksGame, roll, "a"]);
                Assert(((StackPanel)((StackPanel)((Border)dialog.Children[0]).Child).Children[0]).Children.Count == sticks, $"윷가락 {sticks}개면 던지는 연출도 {sticks}개");
            }
            // 이도류 lands two results from one throw: both sets of sticks and both results are shown.
            sticksGame.Players[0].Sticks = null; var dualRoll = new JeungYutRoll { Owner = 0, Value = 2, Second = 1 };
            dialog.Children.Clear();
            typeof(MainWindow).GetMethod("AddYutThrow", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(host, [sticksGame, dualRoll]);
            var dualRow = (StackPanel)((Border)dialog.Children[0]).Child;
            Assert(dualRow.Children.OfType<Border>().Count() == 8 && Find<TextBlock>(dualRow).Any(t => t.Text == "개 + 도!"), "이도류 결과는 윷가락 두 벌과 '개 + 도!'로 표시");
            dialog.Children.Clear();
            typeof(MainWindow).GetMethod("AddYutThrowStage", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(host, [sticksGame, dualRoll, "a"]);
            Assert(((StackPanel)((StackPanel)((Border)dialog.Children[0]).Child).Children[0]).Children.Count == 8, "이도류는 던지는 연출에도 윷가락 두 벌");
            Set(host, "rankingGame", Enum.Parse(typeof(MainWindow).GetNestedType("RankingGame", BindingFlags.NonPublic)!, "JeungYut"));
            Call(host, "ShowRankings");
            Wait(() => Find<TextBlock>((DependencyObject)host.Content).Any(t => t.Text.StartsWith("내 순위  1위")));
            Assert(Buttons(host).Any(b => Label(b) == "증강윷놀이" && b.Style == (Style)host.FindResource("Primary")), "랭킹 보기에 증강윷놀이 탭");
        }
        finally
        {
            Call(host, "DetachYutRoom"); Call(guest, "DetachYutRoom");
            Directory.Delete(root, true);
        }
    }
}
