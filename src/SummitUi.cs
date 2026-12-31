using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;

namespace HeartLab;

internal static class SummitUi
{
    private static readonly SystemFont Face=new(){FontNames=["Microsoft YaHei UI","Microsoft YaHei","SimHei"]};
    private static readonly Color Gold=new("f7d38b");
    private static readonly string[] Ids=[KeyJourney.Red,KeyJourney.Green,KeyJourney.Blue];
    private static readonly (string Zh,string En)[] Names=[("红钥匙","Ruby Key"),("绿钥匙","Emerald Key"),("蓝钥匙","Sapphire Key")];
    private static readonly Color[] Dyes=[new("ff7468"),new("70e5a1"),new("60c5ff")];
    internal static Label Caption(Control parent,string text,Vector2 at,Vector2 size,int font,Color color)
    {
        var label=new Label{Text=text,Position=at,Size=size,HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore};
        label.AddThemeFontOverride("font",Face);
        label.AddThemeFontSizeOverride("font_size",font);
        label.AddThemeColorOverride("font_color",color);
        label.AddThemeColorOverride("font_outline_color",new Color("101826"));
        label.AddThemeConstantOverride("outline_size",4);
        parent.AddChild(label);
        return label;
    }

    private static readonly string[] Parts=["red","green","blue"];
    private static readonly string[] Gems=["ruby","emerald","sapphire"];
    private static readonly (string Zh,string En)[] Hints=[
        ("在休息处回忆","Recall at a Rest Site"),
        ("击败带火的精英","Defeat a burning Elite"),
        ("开启宝箱后放弃遗物","Skip a chest relic")];
    private static string Local((string Zh,string En) pair)=>Words.Pick(pair.Zh,pair.En);

    internal static void Refresh(KeyJourney journey,string? fresh=null)
    {
        if (NRun.Instance?.GlobalUi.TopBar is not {} bar) return;
        var left=bar.LeftContainer;
        if (Summit.State is {CurrentActIndex:>=3} && !journey.InSummit)
        {
            left.GetNodeOrNull<Control>("HeartLabKeys")?.Hide();
            return;
        }
        if (left.GetNodeOrNull<Control>("HeartLabKeys") is not {} keys)
        {
            keys=new Control{Name="HeartLabKeys",CustomMinimumSize=new(70,64),
                MouseFilter=Control.MouseFilterEnum.Pass,SizeFlagsVertical=Control.SizeFlags.ShrinkCenter};
            left.AddChild(keys);
            if(ClassicUi.Get("ui/topPanel/key_slots") is {} slots)
                ClassicUi.Place(keys,slots,new(35,32),62);
            for(int i=0;i<3;i++)
            {
                Control part=ClassicUi.Get("ui/topPanel/key_"+Parts[i]) is {} gem
                    ? ClassicUi.Place(keys,gem,new(35,32),62)
                    : Caption(keys,Local(Names[i])[..1],new(i*23,12),new(24,40),20,Dyes[i]);
                part.Name=Parts[i];
            }
            void OnLanguageChanged()
            {
                if (Summit.Current is {} active) Refresh(active);
            }
            var loc=LocManager.Instance;
            loc.SubscribeToLocaleChange(OnLanguageChanged);
            keys.TreeExiting+=()=>loc.UnsubscribeToLocaleChange(OnLanguageChanged);
        }
        var notes=new string[3];
        for(int i=0;i<3;i++)
        {
            bool have=journey.Has(Ids[i]) || fresh==Ids[i];
            var part=keys.GetNode<Control>(Parts[i]);
            part.Visible=have || part is Label;
            part.Modulate=have ? Colors.White : new Color(1,1,1,.36f);
            if(part is Label label) label.Text=Local(Names[i])[..1];
            notes[i]=Local(Names[i])+"  ·  "+(have?Words.Pick("已取得","Obtained"):Local(Hints[i]));
            if(fresh==Ids[i])
            {
                part.CreateTween().TweenProperty(part,"modulate",Colors.White,.8).From(new Color(3,3,2));
                if(ClassicUi.Get("largeRelics/"+Gems[i]+"_key") is {} pickup)
                {
                    var key=ClassicUi.Place(bar,pickup,new(bar.Size.X/2,260),230);
                    var t=key.CreateTween();
                    t.TweenProperty(key,"scale",Vector2.One,.3).From(Vector2.One*.3f)
                        .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                    t.TweenInterval(.48);
                    t.TweenProperty(key,"global_position",part.GetGlobalRect().GetCenter()-key.PivotOffset,.48)
                        .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
                    t.Parallel().TweenProperty(key,"scale",Vector2.One*.21f,.48);
                    t.TweenCallback(Callable.From(key.QueueFree));
                }
            }
        }
        keys.TooltipText=string.Join("\n",notes);
    }

    internal static void Chest(NTreasureRoomRelicCollection collection,bool enable)
    {
        const string id="BlueKey";
        var old=collection.GetNodeOrNull<Button>(id);
        if (old!=null){old.Disabled=true;old.Visible=false;}
        if(!enable || Summit.Current is not {InSummit:false} keys || keys.Has(KeyJourney.Blue) ||
            Summit.State?.CurrentRoom is not TreasureRoom ||
            RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics is not {Count:>0}) return;
        if(old!=null){old.Disabled=false;old.Visible=true;return;}
        var btn=new Button{Name=id,Flat=true,Size=new(360,174),MouseDefaultCursorShape=Control.CursorShape.PointingHand};
        collection.AddChild(btn);
        btn.SetAnchorsPreset(Control.LayoutPreset.Center);
        btn.Position=collection.Size/2+new Vector2(-180,104);
        btn.AddThemeStyleboxOverride("hover",new StyleBoxEmpty());
        btn.AddThemeStyleboxOverride("pressed",new StyleBoxEmpty());
        if(ClassicUi.Get("largeRelics/sapphire_key") is {} sapphire)
        {
            var icon=ClassicUi.Place(btn,sapphire,new(180,66),234);
            btn.MouseEntered+=()=>icon.CreateTween().TweenProperty(icon,"scale",Vector2.One*1.18f,.13);
            btn.MouseExited+=()=>icon.CreateTween().TweenProperty(icon,"scale",Vector2.One,.13);
        }
        var caption=Caption(btn,Words.Sapphire,new(0,125),new(360,44),Words.Chinese?26:22,new Color("99e2ff"));
        void Translate()
        {
            caption.Text=Words.Sapphire;
            caption.AddThemeFontSizeOverride("font_size",Words.Chinese?26:22);
        }
        var loc=LocManager.Instance;
        loc.SubscribeToLocaleChange(Translate);
        btn.TreeExiting+=()=>loc.UnsubscribeToLocaleChange(Translate);
        if(keys.Party && LocalTreasure.Bind(collection,btn,keys))return;
        btn.Pressed+=()=>{
            var sync=RunManager.Instance.TreasureRoomRelicSynchronizer;
            if (keys.TakingBlue || keys.Has(KeyJourney.Blue) || sync.CurrentRelics is not {Count:>0}) return;
            keys.TakingBlue=true;
            collection.SetSelectionEnabled(false);
            if(keys.Party)
                RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new ClaimTowerKey(LocalContext.GetMe(Summit.State!)!,true));
            else sync.SkipRelicLocally();
        };
    }

    internal static async Task<bool> Rise()
    {
        if(NRun.Instance?.EventRoom is not {} scene || Summit.State is not {} state) return false;
        if(Summit.State?.CurrentRoom is EventRoom {LocalMutableEvent:TheArchitect architect} &&
            AccessTools.Field(typeof(TheArchitect),"_speechBubble").GetValue(architect) is CanvasItem bubble &&
            GodotObject.IsInstanceValid(bubble)) bubble.Hide();
        scene.Layout?.GetNode<Control>("%OptionsContainer").Hide();
        var room=NCombatRoom.Instance;
        var hero=room?.CreatureNodes.FirstOrDefault(n=>n.Entity.IsPlayer && LocalContext.IsMe(n.Entity.Player));
        var enemy=room?.CreatureNodes.FirstOrDefault(n=>n.Entity.IsEnemy);
        if(hero!=null)
        {
            float y=hero.Position.Y;
            var rise=hero.CreateTween();
            rise.TweenProperty(hero,"position:y",y+30,.45).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            rise.Parallel().TweenProperty(hero,"modulate:a",.46,.45);
            rise.TweenInterval(.16);
            rise.TweenProperty(hero,"position:y",y,.27).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            rise.Parallel().TweenProperty(hero,"modulate",Colors.White,.32).From(new Color(2,1.75f,1));
            rise.TweenInterval(.30);
            await hero.ToSignal(rise,Tween.SignalName.Finished);
        }
        if(enemy!=null && GodotObject.IsInstanceValid(enemy))
        {
            var retreat=enemy.CreateTween().SetParallel();
            retreat.TweenProperty(enemy,"position:y",enemy.Position.Y-570,.65).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            retreat.TweenProperty(enemy,"modulate:a",0,.5).SetDelay(.18);
            await enemy.ToSignal(retreat,Tween.SignalName.Finished);
        }
        if(!GodotObject.IsInstanceValid(scene) || !scene.IsInsideTree()) return false;
        return await WaitForProceed(scene,state,"SummitProceed");
    }

    internal static async Task<bool> LeaveWorkshop(NCombatRoom room,RunState state)
    {
        var bg=room.Background;
        foreach(var creature in room.CreatureNodes)
        {
            creature.AnimHideIntent();
            creature.AnimateOutStateDisplay();
        }
        var heart=bg.GetParent().GetNodeOrNull<Node2D>("ClassicHeart");
        if(room.FindChild("LastHeartbeat",true,false) is CanvasItem pulse)pulse.Hide();
        if(heart!=null)
        {
            heart.Show();
            bg.Hide();
            var clock=RoomTiming.Break;
            if(!clock.Skip)
            {
                ChamberFx.Fracture(room,bg,clock);
                await MegaCrit.Sts2.Core.Commands.Cmd.Wait(clock.Seconds(clock.Length),ignoreCombatEnd:true);
            }
        }
        if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree() || Summit.State!=state)return false;
        return await WaitForProceed(room,state,"SummitVictoryProceed");
    }

    private static async Task<bool> WaitForProceed(Node scene,RunState state,string name)
    {
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var proceed=GD.Load<PackedScene>("res://scenes/ui/proceed_button.tscn").Instantiate<NProceedButton>();
        proceed.Name=name;
        scene.AddChild(proceed);
        proceed.Initialize(state);
        proceed.UpdateText(NProceedButton.ProceedLoc);
        proceed.TreeExiting+=()=>done.TrySetResult(false);
        proceed.Released+=_=>{
            if(!done.TrySetResult(true))return;
            proceed.Disable();
            proceed.QueueFree();
        };
        proceed.Enable();
        return await done.Task;
    }

    private const double FadeOut=.8, Reveal=1, BannerIn=.5, Hold=1.2;

    // Keep the same curtain across the scene change. Moving the hero to the
    // results layer and retiring combat controls must happen behind solid black.
    internal static void RevealVictory(NRun run,Action open)
    {
        var curtain=new CanvasLayer{Name="SummitCurtain",Layer=90};
        var black=new ColorRect{Color=Colors.Black,Modulate=new Color(1,1,1,0)};
        run.AddChild(curtain);
        curtain.AddChild(black);
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var fade=curtain.CreateTween();
        fade.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        fade.TweenProperty(black,"modulate:a",1,FadeOut);
        fade.TweenCallback(Callable.From(()=>{
            if(run!=NRun.Instance)return;
            run.GlobalUi.TopBar.Hide();
            run.GlobalUi.RelicInventory.Hide();
            run.GlobalUi.MultiplayerPlayerContainer.Hide();
            NCombatRoom.Instance?.Ui.Hide();
            open();
        }));
        fade.TweenProperty(black,"modulate:a",0,Reveal);
        fade.TweenCallback(Callable.From(curtain.QueueFree));
    }

    // Skip the loss-quote page; let the game populate its own breakdown,
    // score bar, badges, unlocks and return button exactly once.
    internal static Task ShowScore(NGameOverScreen screen)
    {
        if(Summit.Current is {Party:true} && NCombatRoom.Instance is {} room)
        {
            // The game reparents the whole party in battle formation. On a
            // personal victory screen that puts the front hero over the score.
            var local=room.CreatureNodes.FirstOrDefault(n=>LocalContext.IsMe(n.Entity.Player));
            if(local!=null)
            {
                var shift=Vector2.Right*(screen.GlobalPosition.X+screen.Size.X*.25f-local.Visuals.GlobalPosition.X);
                foreach(var node in room.CreatureNodes)
                {
                    if(node==local || LocalContext.IsMe(node.Entity.PetOwner))
                        node.Visuals.GlobalPosition+=shift;
                    else node.Visuals.Hide();
                }
            }
        }
        // The game caches the button's tween destination in _Ready. Leave a
        // full row below the discoveries even on a run with an ascension unlock.
        var exit=screen.GetNode<NReturnToMainMenuButton>("%MainMenuButton");
        ref var target=ref AccessTools.FieldRefAccess<NReturnToMainMenuButton,Vector2>(exit,"_showPosition");
        target.Y=screen.Size.Y-94;
        var banner=screen.GetNode<NCommonBanner>("%Banner");
        var home=banner.Position.Y;
        var portraitY=home+screen.Size.Y*.13f;
        var intro=screen.CreateTween();
        intro.TweenInterval(Reveal);
        intro.TweenProperty(banner,"modulate:a",1,BannerIn).From(0f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        intro.Parallel().TweenProperty(banner,"position:y",portraitY,BannerIn).From(portraitY+50)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        intro.TweenInterval(Hold);
        // At 3.5 s the banner rises. The native summary completes the last
        // 32 px of the movement and starts the score lines automatically.
        intro.TweenProperty(banner,"position:y",home,.29)
            .SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Quad);
        intro.TweenCallback(Callable.From(()=>{
            AccessTools.Method(typeof(NGameOverScreen),"OpenSummaryScreen").Invoke(screen,[null]);
        }));
        return Task.CompletedTask;
    }

    internal static async Task Total(NGameOverScreen screen,int score,Task lines)
    {
        await lines;
        if(!GodotObject.IsInstanceValid(screen) || !screen.IsInsideTree()) return;
        var group=screen.GetNode<GridContainer>("%ScoreLineContainer").GetParent<Control>();
        var line=new ColorRect{Color=new Color("e6c28185"),CustomMinimumSize=new(0,2)};
        group.AddChild(line);
        var total=NScoreLine.Create(Words.Total,score.ToString("N0"),ArchitectCrest.Face);
        group.AddChild(total);
        foreach(string path in new[]{"%Label","%Score"})
        {
            var label=total.GetNode<Label>(path);
            label.AddThemeColorOverride("font_color",Gold);
            label.AddThemeFontSizeOverride("font_size",32);
        }
        total.GetNode<TextureRect>("%Icon").SelfModulate=Gold;
        var unlock=screen.GetNode<RichTextLabel>("%VictoryDamageLabel").Text;
        if(unlock.Length>0)
        {
            var note=new Label{HorizontalAlignment=HorizontalAlignment.Center,
                MouseFilter=Control.MouseFilterEnum.Ignore,Text=unlock};
            note.AddThemeFontOverride("font",Face);
            note.AddThemeFontSizeOverride("font_size",23);
            note.AddThemeColorOverride("font_color",new Color("8cdfee"));
            group.AddChild(note);
        }
        await total.AnimateIn();
    }
}
