using Godot;
using MegaCrit.Sts2.Core.Localization;
using static HeartLab.Words;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Saves;

namespace HeartLab;

internal sealed partial class Picker(NMainMenu menu)
{
    private const int Rows = 7;
    private static readonly Color Bright = new("fff1d5"), Muted = new("b3c2ca"), Gold = new("f6ce85");
    private static readonly Color Panel = new("172431"), Raised = new("263949"), Accent = new("8e3342");
    private static readonly SystemFont Font = new() { FontNames = ["Microsoft YaHei UI","Microsoft YaHei","PingFang SC","Noto Sans CJK SC","SimHei"] };
    private static string? lastError;
    private static long? lastTime;
    private static int lastProfile = -1;
    private static bool fullHealth = true, soloOnly = true;
    private static int outcome;
    private static readonly (string Zh,string En)[] Categories =
        [("全部通关","All Wins"),("普通通关","Act III Wins"),("塔冠胜利","Act IV Wins"),("四幕战败","Act IV Losses")];
    private static string? hero;
    private CancellationTokenSource? scan;
    private SaveManager? watching;
    private readonly List<Button> rows = [];
    private Win[] wins = [], filtered = [];
    private string[] heroes = [];
    private int page, selected, skipped;
    private Challenge? choice;
    private EncounterModel? target;
    private Button open = null!, filter = null!, mode = null!, result = null!, health = null!, previous = null!,
        next = null!, launch = null!, architect = null!, gate = null!, close = null!;
    private Label heading = null!, summary = null!, position = null!, title = null!, stats = null!, inventory = null!;
    private ScrollContainer scroll = null!;
    private ColorRect shade = null!;
    private bool loading, starting;

    internal void Attach()
    {
        open = ButtonAt(menu,Rematch,0,0,155,58,null,Accent,25);
        open.Name = "HeartLab";
        open.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft,Control.LayoutPresetMode.KeepSize);
        open.Position += new Vector2(38,-50);
        open.Pressed += Open;
        AddKeySwitch();
        var locale=LocManager.Instance;
        locale.SubscribeToLocaleChange(Translate);
        open.TreeExiting += () => {
            locale.UnsubscribeToLocaleChange(Translate);
            StopWatching();
        };
        var main = menu.GetNode<Control>("MainMenuTextButtons");
        main.VisibilityChanged += () => open.Visible = main.Visible;
        open.Visible = main.Visible;
        if (lastError != null) Open();
        OnAttached();
    }
    partial void OnAttached();

    private void Translate()
    {
        open.Text=Rematch;
        RefreshKeySwitch();
        if (shade==null) return;
        heading.Text=Rematch;
        close.Text=Pick("关闭","Close");
        previous.Text=Pick("上一页","Previous");
        next.Text=Pick("下一页","Next");
        gate.Text=Pick("挑战门扉",target==null ? "Fight the Doormaker" : "Doormaker");
        launch.Text=Pick("挑战腐化之心","Corrupt Heart");
        architect.Text=Pick("挑战建筑师",target==null ? "Fight the Architect" : "Architect");
        if (watching!=null && !loading && !starting) Filter(lastTime);
    }

    private void Build()
    {
        shade = new ColorRect { Color = new Color("050b13dc"), MouseFilter = Control.MouseFilterEnum.Stop };
        menu.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer();
        shade.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var frame = new Panel { CustomMinimumSize = new(1140,700) };
        frame.AddThemeStyleboxOverride("panel",Box(Panel,new("516070"),15,1));
        center.AddChild(frame);
        heading = Text(frame,"",38,24,159,55,36,Gold);
        summary = Text(frame,"",200,30,770,44,20,Muted);
        summary.HorizontalAlignment = HorizontalAlignment.Right;
        close = ButtonAt(frame,"",1000,29,100,46,Close);
        Fill(frame,38,96,1063,1);
        filter = ButtonAt(frame,"",38,120,156,48,() => {
            int current = Array.IndexOf(heroes,hero);
            hero = current + 1 == heroes.Length ? null : heroes[current+1];
            Filter();
        });
        mode = ButtonAt(frame,"",204,120,124,48,() => { soloOnly = !soloOnly; Filter(); },Raised,19);
        result = ButtonAt(frame,"",338,120,155,48,() => {
            outcome = (outcome+1)%Categories.Length;
            Filter();
        },Raised,19);
        for (int i=0; i<Rows; i++)
        {
            int index = i;
            rows.Add(ButtonAt(frame,"",38,182+60*i,455,53,() => Select(page*Rows+index),Raised,20));
        }
        previous = ButtonAt(frame,"",38,621,124,46,() => Select((page-1)*Rows));
        position = Text(frame,"",165,621,201,46,20,Muted);
        position.HorizontalAlignment = HorizontalAlignment.Center;
        next = ButtonAt(frame,"",369,621,124,46,() => Select((page+1)*Rows));
        Fill(frame,523,120,1,547);
        title = Text(frame,"",555,116,364,45,25,Bright);
        health = ButtonAt(frame,"",925,120,175,45,() => { fullHealth = !fullHealth; Preview(); },Raised,19);
        stats = Text(frame,"",555,162,545,40,19,Muted);
        scroll = At(frame,new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },555,222,545,366);
        inventory = new Label {
            CustomMinimumSize=new(510,0), AutowrapMode=TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
        scroll.AddChild(inventory);
        Style(inventory,20,Bright);
        inventory.AddThemeConstantOverride("line_spacing",6);
        gate = ButtonAt(frame,"",555,610,171,57,
            () => Launch(ModelDb.Encounter<GateTrial>()),new Color("78522e"),21);
        launch = ButtonAt(frame,"",737,610,180,57,() => Launch(target),Accent,21);
        architect = ButtonAt(frame,"",928,610,172,57,
            () => Launch(ModelDb.Encounter<TowerTrial>()),new Color("216071"),21);
        shade.GuiInput += ev => {
            if (ev is InputEventKey { Keycode: Key.Escape, Pressed: true }) { shade.AcceptEvent(); Close(); }
        };
        shade.FocusMode = Control.FocusModeEnum.All;
    }

    private void Open()
    {
        if (watching != null || loading || starting || menu.SubmenuStack.SubmenusOpen) return;
        if (shade == null) Build();
        shade!.Show();
        shade.GrabFocus();
        open.Disabled = true;
        target = Challenge.FindHeart();
        Translate();
        launch.Visible = target != null;
        gate.Size = new(target == null ? 263 : 171,57);
        architect.Position = new(target == null ? 836 : 928,610);
        architect.Size = new(target == null ? 264 : 172,57);
        watching = SaveManager.Instance;
        watching.ProfileIdChanged += Refresh;
        Refresh(watching.CurrentProfileId);
    }

    private void StopWatching()
    {
        if (watching != null) watching.ProfileIdChanged -= Refresh;
        watching = null;
        scan?.Cancel();
        loading = false;
    }

    private void Close()
    {
        if (starting) return;
        StopWatching();
        shade.Hide();
        open.Disabled = false;
        open.GrabFocus();
    }

    private async void Refresh(int profile)
    {
        scan?.Cancel();
        using var request = new CancellationTokenSource();
        scan = request;
        loading = true;
        try
        {
            if (lastProfile != profile)
            {
                hero = null;
                soloOnly = fullHealth = true;
                outcome = 0;
                lastTime = null;
                lastError = null;
                lastProfile = profile;
            }
            wins = [];
            skipped = 0;
            ShowRecords();
            var profileText=Pick($"存档 {profile}",$"Profile {profile}");
            var reading=Pick("正在读取战绩","Loading runs");
            summary.Text = $"{profileText}    ·    {reading}…";
            title.Text = inventory.Text = "";
            async Task NextFrame(int done,int total)
            {
                summary.Text = $"{profileText}    ·    {reading}   {done} / {total}";
                await shade.ToSignal(shade.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            var records = await History.Scan(profile,NextFrame,request.Token);
            if (request.IsCancellationRequested) return;
            (wins, skipped) = records;
            if (wins.Length > 0 && wins.All(x=>x.PartySize>1)) soloOnly = false;
            if (wins.Length > 0 && wins.All(x=>x.Result==Outcome.Fallen)) outcome = 3;
            if (!wins.Any(w=>w.Hero==hero)) hero = null;
            ShowRecords();
            if (lastError != null) ShowLaunchError();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception e)
        {
            if (request.IsCancellationRequested) return;
            GD.PushError($"[HeartLab] Read: {e}");
            summary.Text = Pick($"存档 {profile}",$"Profile {profile}");
            title.Text = Pick("暂时无法读取战绩","Could not load runs");
            inventory.Text = Pick("请关闭后重新打开「再战」。","Close and reopen Rematch.");
        }
        finally
        {
            if (scan == request) { loading = false; scan = null; }
        }
    }

    private void ShowRecords()
    {
        heroes = wins.Select(x=>x.Hero).Distinct().Order().ToArray();
        filter.Disabled = mode.Disabled = result.Disabled = wins.Length == 0;
        Filter(lastTime);
    }

    private void Filter(long? time=null)
    {
        string arrow=Pick("   ›","  ›");
        filter.Text = (hero == null ? Pick("全部角色","All Heroes") : NameOf(hero)) + arrow;
        mode.Text = (soloOnly ? Pick("仅单人","Solo") : Pick("含联机","Incl. Co-op")) + arrow;
        result.Text = Pick(Categories[outcome].Zh,Categories[outcome].En)+arrow;
        Fit(filter,21);
        Fit(mode,19);
        Fit(result,19);
        filtered = wins.Where(w => (!soloOnly || w.PartySize==1) &&
            (outcome==0 ? w.Result!=Outcome.Fallen : (int)w.Result==outcome-1) &&
            (hero==null || w.Hero==hero)).ToArray();
        summary.Text = Pick($"存档 {lastProfile}    ·    {filtered.Length} 局",
            $"Profile {lastProfile}    ·    {Units(filtered.Length,"run")}") +
            (skipped==0 ? "" : Pick($"    ·    跳过 {skipped} 条",$"    ·    {skipped} skipped"));
        Select(Math.Max(0,Array.FindIndex(filtered,w=>w.Time==time)));
    }

    private void Select(int index)
    {
        if (starting) return;
        page = (selected=index) / Rows;
        if (filtered.Length>0) lastTime=filtered[index].Time;
        for (int i=0;i<Rows;i++)
        {
            int n = page*Rows+i;
            var row = rows[i];
            row.Visible = n < filtered.Length;
            if (!row.Visible) continue;
            var w = filtered[n];
            var date = DateTimeOffset.FromUnixTimeSeconds(w.Time).LocalDateTime;
            var difficulty=w.Dread ? Pick("恐惧","Dread") : $"A{w.Ascension}";
            row.Text = Chinese
                ? $"{date:yy.MM.dd}    {NameOf(w.Hero)}    {difficulty}    {w.Cards} 张" +
                  (w.PartySize>1 ? $"    {w.PartySize}人" : w.Result==Outcome.Summit ? "    塔冠" : "")
                : $"{date:yyyy-MM-dd}   {NameOf(w.Hero)}   {difficulty}   {Units(w.Cards,"card")}" +
                  (w.PartySize>1 ? $"   {w.PartySize}P" : w.Result==Outcome.Summit ? "   IV" : "");
            Fit(row,20);
            row.TooltipText = $"{date:yyyy-MM-dd HH:mm}   " + Pick($"{w.Relics} 件遗物",Units(w.Relics,"relic"));
            row.AddThemeStyleboxOverride("normal",n==selected ? Box(new("4c3b3b"),Gold,7,2) : Box(Raised));
            row.AddThemeColorOverride("font_color",n==selected ? Gold : Bright);
        }
        previous.Disabled = page==0;
        next.Disabled = (page+1)*Rows>=filtered.Length;
        position.Text = filtered.Length==0 ? "" : $"{page+1}   /   {(filtered.Length+Rows-1)/Rows}";
        choice = null;
        if (filtered.Length > 0)
        {
            var w = filtered[selected];
            title.Text = NameOf(w.Hero)+"   ·   "+(w.Dread ? Pick("恐惧","Dread") : Pick($"进阶 {w.Ascension}",$"Ascension {w.Ascension}"));
            try
            {
                choice = Challenge.Read(w);
                var source = choice.Source;
                stats.Text = Chinese
                    ? $"{w.Cards} 张牌    {w.Relics} 件遗物    {source.Potions.Count()} 瓶药水    {choice.Gold} 金币"
                    : $"{Units(w.Cards,"card")}    {Units(w.Relics,"relic")}    {Units(source.Potions.Count(),"potion")}    {choice.Gold} gold";
                var deck = source.Deck.Select(c => ModelDb.GetById<CardModel>(c.Id!).Title +
                    (c.CurrentUpgradeLevel switch { 0=>"",1=>"+",var n=>"+"+n }));
                var relics = source.Relics.Select(r => ModelDb.GetById<RelicModel>(r.Id!).Title.GetFormattedText());
                var potions = source.Potions.Select(p => ModelDb.GetById<PotionModel>(p.Id!).Title.GetFormattedText());
                inventory.Text = Pick("牌组\n","Deck\n") + string.Join("  ·  ",deck.GroupBy(x=>x).Select(g=>g.Key+(g.Count()>1 ? $" ×{g.Count()}" : ""))) +
                    Pick("\n\n遗物\n","\n\nRelics\n") + string.Join("  ·  ",relics) +
                    (source.Potions.Any() ? Pick("\n\n药水\n","\n\nPotions\n") + string.Join("  ·  ",potions) : "");
            }
            catch (Exception e)
            {
                choice = null;
                stats.Text = Pick("无法完整还原这局战绩","Could not restore this run");
                inventory.Text = e.Message;
                GD.Print($"[HeartLab] {e}");
            }
        }
        else
        {
            title.Text = wins.Length==0 ? Pick("暂无可用战绩","No runs available") : Pick("没有匹配的战绩","No matching runs");
            stats.Text = inventory.Text = "";
        }
        scroll.ScrollVertical = 0;
        Fit(title,25);
        Fit(stats,19);
        Preview();
    }

    private void Preview()
    {
        health.Disabled = architect.Disabled = gate.Disabled = choice==null;
        bool fallen=choice?.History.Win==false;
        health.Disabled|=fallen;
        health.Text = choice==null ? Pick("生命值","HP") : (fullHealth || fallen)
            ? Pick("满血","Full HP")+$"   {choice.MaxHp}/{choice.MaxHp}"
            : Pick("通关血量","Run HP")+$"   {choice.Hp}/{choice.MaxHp}";
        Fit(health,19);
        launch.Visible = target!=null;
        launch.Disabled = choice==null;
    }

    private void ShowLaunchError()
    {
        stats.Text = Pick("未能开始挑战","Could not start rematch");
        inventory.Text = lastError;
        scroll.ScrollVertical = 0;
        lastError = null;
    }

    private async void Launch(EncounterModel? encounter)
    {
        if (starting || loading) return;
        if (encounter == null) return;
        if (choice == null) return;
        starting = true;
        if (filtered[selected].Profile != SaveManager.Instance.CurrentProfileId)
        {
            starting = false;
            Refresh(SaveManager.Instance.CurrentProfileId);
            return;
        }
        gate.Disabled = architect.Disabled = launch.Disabled = health.Disabled =
            filter.Disabled = mode.Disabled = result.Disabled = close.Disabled = true;
        try { await choice.Start(encounter, fullHealth || !choice.History.Win); }
        catch (Exception e)
        {
            lastError = e.Message;
            starting = false;
            var current = MegaCrit.Sts2.Core.Nodes.NGame.Instance?.MainMenu;
            if (current==menu)
            {
                close.Disabled = filter.Disabled = mode.Disabled = result.Disabled = false;
                Preview();
                ShowLaunchError();
            }
            else current?.GetNodeOrNull<Button>("HeartLab")?.EmitSignal(BaseButton.SignalName.Pressed);
        }
    }

    private static string NameOf(string id)
    {
        string name=ModelDb.AllCharacters.FirstOrDefault(c=>c.Id.Entry==id)?.Title.GetFormattedText() ?? id;
        return name.StartsWith("The ",StringComparison.Ordinal) ? name[4..] : name;
    }

    private static string Units(int count,string noun)=>$"{count} {noun}"+(count==1?"":"s");

    private static void Fit(Control control,int size)
    {
        string value=control is Button b ? b.Text : ((Label)control).Text;
        float width=control.Size.X-(control is Button ? 12 : 0);
        while(size>16 && Font.GetStringSize(value,fontSize:size).X>width) size--;
        control.AddThemeFontSizeOverride("font_size",size);
    }

    private static T At<T>(Control parent,T child,int x,int y,int w,int h) where T:Control
    {
        parent.AddChild(child);
        child.Position=new(x,y);
        child.Size=new(w,h);
        return child;
    }

    private static void Style(Control c,int size,Color color)
    {
        c.AddThemeFontOverride("font",Font);
        c.AddThemeFontSizeOverride("font_size",size);
        c.AddThemeColorOverride("font_color",color);
    }
    private static Label Text(Control parent,string text,int x,int y,int w,int h,int size,Color color)
    {
        var c=At(parent,new Label { Text=text,VerticalAlignment=VerticalAlignment.Center,ClipText=true },x,y,w,h);
        Style(c,size,color);
        return c;
    }
    private static void Fill(Control parent,int x,int y,int w,int h) =>
        At(parent,new ColorRect { Color=new("40505e") },x,y,w,h);
    private static StyleBoxFlat Box(Color color,Color border=default,int corners=7,int width=0)
    {
        var box=new StyleBoxFlat { BgColor=color, BorderColor=border };
        box.SetCornerRadiusAll(corners);
        box.SetBorderWidthAll(width);
        return box;
    }
    private static Button ButtonAt(Control parent,string caption,int x,int y,int w,int h,Action? action,Color? color=null,int size=21)
    {
        var btn=At(parent,new Button { Text=caption, ClipText=true,MouseDefaultCursorShape=Control.CursorShape.PointingHand },x,y,w,h);
        var bg=color??Raised;
        Style(btn,size,Bright);
        btn.AddThemeStyleboxOverride("normal",Box(bg));
        btn.AddThemeStyleboxOverride("hover",Box(bg.Lightened(.12f)));
        btn.AddThemeStyleboxOverride("pressed",Box(bg.Darkened(.25f)));
        btn.AddThemeStyleboxOverride("disabled",Box(bg.Darkened(.3f)));
        btn.AddThemeStyleboxOverride("focus",Box(Colors.Transparent,Gold,7,1));
        if (action!=null) btn.Pressed += action;
        return btn;
    }
}
