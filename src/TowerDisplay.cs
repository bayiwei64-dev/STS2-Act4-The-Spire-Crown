using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Rooms;

namespace HeartLab;

// Only the active room is revealed. Native HP and intent widgets
// still compute and show the actual values, including the player's modifiers.
internal sealed class TowerDisplay
{
    private readonly TowerKeeper boss;
    private readonly NCombatRoom room;
    private readonly BackgroundAssets[] scenes;
    private RoomAura? aura;
    private Sign? active;
    private readonly Dictionary<Chamber,Node2D> backdrops=[];
    private RoomAura? dial,charge;
    private Node2D? heart;
    private CanvasItem? alternate;
    private Node2D? transition, dormantHeart;
    private Action? heartbeat;
    private ArchitectWard? field;
    private Tween? collapse;
    private float settle;
    private readonly HashSet<CardModel> scattered = [];

    internal TowerDisplay(TowerKeeper model, NCombatRoom combat, BackgroundAssets[] backgrounds)
    {
        boss = model;
        room = combat;
        scenes = backgrounds;
        if(room.Background!=null) PrepareScenes();
        else Callable.From(()=>{ if(GodotObject.IsInstanceValid(room) && room.IsInsideTree()) PrepareScenes(); }).CallDeferred();
        // The default story intent is obscured by other mods' top overlays.
        if (room.GetCreatureNode(boss.Creature) is { } actor)
        {
            var delta = new Vector2(0,87);
            actor.Visuals.GetNode<Marker2D>("IntentPos").Position += delta;
            actor.IntentContainer.Position += delta * actor.Visuals.Scale.X;
        }
        Refresh();
    }

    internal void Refresh()
    {
        if (!GodotObject.IsInstanceValid(room)) return;
        var p=boss.Progress;
        if(p.Broken)CombatSigns.Show(boss.Creature,Sign.Ward);
        else CombatSigns.Remove(boss.Creature,Sign.Ward);
        Sign? next=p.Room is Chamber.Summit or Chamber.Clock or Chamber.Automaton or Chamber.Champ
            ? null : Mark(p.Room,p.DazeNext);
        if(active!=next)
        {
            if(active is {} old) CombatSigns.Remove(boss.Creature,old);
            active=next;
        }
        if(next is {} sign)CombatSigns.Show(boss.Creature,sign,Count(p));
        void Carry(Sign kind,bool visible,int count)
        {
            if(visible)CombatSigns.Show(boss.Creature,kind,count);
            else CombatSigns.Remove(boss.Creature,kind);
        }
        Carry(Sign.Automaton,p.Charged,TowerProgress.CopperBonus);
        Carry(Sign.Clock,p.LocalClock,p.Clock);
        Carry(Sign.Champ,p.RoomStrength>0,p.RoomStrength);
        if(!p.Charged){charge?.Clear();charge=null;}
        if (p.LocalClock) dial?.Tick(p.Clock);
        else if (dial!=null)
        {
            if (p.Clock==TowerProgress.ClockLimit && !p.Broken) dial.Midnight();
            else dial.Clear();
            dial=null;
        }
    }

    internal static Sign Mark(Chamber chamber,bool ready)=>chamber switch
    {
        Chamber.Guardian=>Sign.Guardian, Chamber.Hexaghost=>Sign.Hexaghost,
        Chamber.Slime=>Sign.Slime, Chamber.Automaton=>Sign.Automaton,
        Chamber.Collector=>Sign.Collector, Chamber.Champ=>Sign.Champ,
        Chamber.Awakened=>Sign.Awakened, Chamber.Twins=>ready?Sign.Twins:Sign.Rest,
        Chamber.Clock=>Sign.Clock, Chamber.Heart=>Sign.Heart,
        _=>throw new ArgumentOutOfRangeException(nameof(chamber))
    };

    private static int Count(TowerProgress p)=>p.Room switch
    {
        Chamber.Clock=>p.Clock, Chamber.Champ=>p.RoomStrength, Chamber.Heart=>p.Pulse,
        Chamber.Automaton=>TowerProgress.CopperBonus,
        Chamber.Guardian=>TowerProgress.ShellDamage, Chamber.Hexaghost=>TowerProgress.BurnsPerAttack, _=>0
    };

    internal bool BeginStrengthen()=>GodotObject.IsInstanceValid(room) && room.IsInsideTree() &&
        room.GetCreatureNode(boss.Creature) is {} actor &&
        ArchitectSurge.Play(room,actor,boss.Progress.Bar==TowerProgress.Bars);

    internal void Beat()
    {
        if(!GodotObject.IsInstanceValid(room))return;
        if(active is {} sign)CombatSigns.Trigger(boss.Creature,sign);
        aura?.Trigger();
        if(active==Sign.Heart)heartbeat?.Invoke();
    }

    // Only an intact Automaton room charges the beam.
    internal async Task Hyperbeam(Creature target)
    {
        if(room.GetCreatureNode(boss.Creature)?.Visuals.SpineBody is not {} spine ||
           room.GetCreatureNode(target) is not {} hero ||
           spine.GetGlobalBoneTransform("flame") is not {} flame) return;
        var beam=NHyperbeamVfx.Create(flame.Origin,hero.VfxSpawnPosition);
        if(beam==null)return;
        // The original emitter is stationary. Keep its charge rings and core
        // in the staff's frame of reference while the Architect lifts it.
        foreach(var particles in beam.FindChildren("*","GPUParticles2D",true,false).OfType<GpuParticles2D>())
            particles.LocalCoords=true;
        room.CombatVfxContainer.AddChild(beam);
        void Aim(GodotObject _)
        {
            if(!GodotObject.IsInstanceValid(hero) || spine.GetGlobalBoneTransform("flame") is not {} tip)return;
            beam.GlobalPosition=tip.Origin;
            beam.ApplyRotation(tip.Origin,hero.VfxSpawnPosition);
        }
        var follow=Callable.From<GodotObject>(Aim);
        spine.ConnectWorldTransformsChanged(follow);
        beam.TreeExiting+=()=>{
            if(GodotObject.IsInstanceValid(spine.BoundObject))spine.DisconnectWorldTransformsChanged(follow);
        };
        await Cmd.Wait(.5f);
        if(!GodotObject.IsInstanceValid(beam) || !GodotObject.IsInstanceValid(hero) ||
           NCombatRoom.Instance!=room || !beam.IsInsideTree())return;
        if(NHyperbeamImpactVfx.Create(beam.GlobalPosition,hero.VfxSpawnPosition) is {} hit)
            room.CombatVfxContainer.AddChild(hit);
    }

    internal void TimeWarp()=>ClassicCombatFx.TimeWarp(room);

    // BeforeDamage fires once per strike, not once per player or HP loss.
    internal void Impact(bool hammer)
    {
        if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree() || TowerFx.Speed>=4)return;
        // CreatureCmd installs a generic shake on damage or full block.
        // Replace it after the hit, before rendering, without delaying combat.
        room.CreateTween().TweenCallback(Callable.From(()=>{
            if(hammer)TowerFx.Punch(room,30,.50,90);
            else TowerFx.Punch(room,15,.30,Random.Shared.Next(2)*90);
        }));
        if(!hammer)return;
        var edge=new Sprite2D{Name="HammerFlash",Centered=false,TopLevel=true,
            Texture=SignArt.Effect("borderGlow2")!,Material=TowerFx.Add,Modulate=new Color("be65ff00")};
        room.AddChild(edge);
        edge.Scale=room.GetViewportRect().Size/edge.Texture.GetSize();
        var flash=edge.CreateTween();
        flash.TweenProperty(edge,"modulate:a",.8f,.035);
        flash.TweenProperty(edge,"modulate:a",0f,.24).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        flash.TweenCallback(Callable.From(edge.QueueFree));
    }

    // The three variants of each floor reuse one set of atlas pages.
    private void PrepareScenes()
    {
        var pages=new Dictionary<string,Texture2D>();
        foreach(var chamber in Enum.GetValues<Chamber>().Where(c=>c!=Chamber.Summit))
        {
            try
            {
                if(ClassicRooms.Create(chamber,pages) is not {} view)continue;
                view.Hide();
                ClassicRooms.Attach(view,room.Background,room);
                backdrops[chamber]=view;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                GD.PushWarning($"HeartLab: 无法读取一代{chamber}房间，使用二代背景：{e.Message}");
            }
        }
        heart=backdrops.GetValueOrDefault(Chamber.Heart);
        ChangeScene(0,default);
    }

    private void ChangeScene(int index,RoomTiming timing)
    {
        var original=room.Background;
        if(transition!=null && GodotObject.IsInstanceValid(transition))
        {
            transition.Hide();
            transition.QueueFree();
        }
        if(dormantHeart!=null)
        {
            dormantHeart.Hide();
            dormantHeart.QueueFree();
            dormantHeart=null;
        }
        var outgoing=alternate ?? (CanvasItem?)heart ?? original;
        if (alternate!=null) { alternate.Hide(); if(alternate is NCombatBackground)alternate.QueueFree(); alternate=null; }
        if(index!=0 && backdrops.TryGetValue(boss.Progress.Backdrop,out var ready))
        {
            alternate=ready;
            ready.Show();
        }
        if(index!=0 && alternate==null)
        {
            alternate=NCombatBackground.Create(scenes[index]);
            original.AddSibling(alternate);
        }
        // The native room behind the three fabricated ones is the Act III
        // workshop, including the game's live heart and apparatus. Expose
        // it under the last falling fragments and keep it until victory.
        bool workshop=boss.Progress.Bar==TowerProgress.Bars ||
            (boss.Progress.Bar==TowerProgress.Bars-1 && boss.Progress.Broken);
        if(heart!=null)heart.Visible=index==0 && !workshop;
        original.Visible=workshop || (alternate==null && heart==null);
        CanvasItem current=workshop ? original : alternate ?? (CanvasItem?)heart ?? original;
        current.Modulate=workshop && !timing.Skip?new Color("a28796"):Colors.White;
        if(timing.Skip)return;
        if(workshop && boss.Progress.Broken)dormantHeart=HeartLink.Dormant(room);
        transition=boss.Progress.Broken
            ? ChamberFx.Fracture(room,outgoing,timing)
            : ChamberFx.Arrive(room,current,heart,boss.Progress.Bar==TowerProgress.Bars,timing,boss);
    }

    internal Task CollectorEntrance(Creature player)=>ChamberFx.Curse(room,boss.Creature,player);

    // Wait for falling slabs only at handover, never between hits.
    internal async Task WaitForDebris()
    {
        if(collapse!=null && collapse.IsValid())
        {
            float remaining=settle-(float)collapse.GetTotalElapsedTime();
            if(remaining>0)await Cmd.Wait(remaining);
        }
        collapse=null;
    }

    internal void Shatter()
    {
        scattered.Clear();
        if(!GodotObject.IsInstanceValid(room)) return;
        aura?.Clear();
        aura=null;
        var timing=RoomTiming.Break;
        ChangeScene(0,timing);
        if(!timing.Skip && transition!=null)
        {
            settle=timing.Seconds(timing.Length);
            collapse=transition.CreateTween();
            collapse.TweenInterval(settle);
        }
        Refresh();
        if (room.GetCreatureNode(boss.Creature) is { } actor)
            field=new ArchitectWard(actor.Hitbox,timing);
    }

    internal void RefreshLimit()
    {
        if(!GodotObject.IsInstanceValid(room) || boss.Progress.Invincible is not int left)return;
        CombatSigns.Show(boss.Creature,Sign.Invincible,left);
        if(left==0 && field==null && room.GetCreatureNode(boss.Creature) is {} actor)
            field=new ArchitectWard(actor.Hitbox,default);
        else if(left>0 && field!=null)
        {
            field.Release(default);
            field=null;
        }
    }

    internal void Deflect()
    {
        field?.Strike();
        CombatSigns.Trigger(boss.Creature,boss.Progress.Invincible==0?Sign.Invincible:Sign.Ward);
    }

    internal void Shift(RoomTiming timing)
    {
        if(!GodotObject.IsInstanceValid(room))return;
        int bar=boss.Progress.Bar;
        field?.Release(timing);
        field=null;
        Refresh();
        ChangeScene(bar==TowerProgress.Bars ? 0 : bar,timing);
    }

    internal void Land()
    {
        if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree())return;
        if(boss.Progress.Bar==TowerProgress.Bars)heartbeat=HeartLink.Pulse(room,boss);
    }

    internal void TrackPreview(CardModel card) => scattered.Add(card);

    // PreviewCardPileAdd returns immediately. The original card node stays in its
    // preview container until the flight to the pile finishes, including the trail.
    private async Task WaitForScatteredCards()
    {
        var ui=room.Ui;
        var batch=ui.CardPreviewContainer.GetChildren().Concat(ui.MessyCardPreviewContainer.GetChildren())
            .OfType<NCard>().Where(card=>card.Model is {} model && scattered.Contains(model)).ToArray();
        var tree=room.GetTree();
        // A replaced or stalled preview must not hold the turn indefinitely.
        double remaining=3.5;
        while(remaining>0 && GodotObject.IsInstanceValid(room) && room.IsInsideTree() &&
              batch.Any(card=>GodotObject.IsInstanceValid(card) && card.IsInsideTree()))
        {
            remaining-=room.GetProcessDeltaTime();
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
        }
    }

    internal async Task Rotate()
    {
        if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree())return;
        var timing=ChamberFx.ExchangeTiming;
        if(scattered.Count>0)
        {
            if(!timing.Skip)await WaitForScatteredCards();
            scattered.Clear();
            if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree())return;
        }
        var outgoing=alternate;
        var previous=aura;
        aura=null;
        ChangeScene(boss.Progress.Bar,default);
        Refresh();
        if(timing.Skip || outgoing==null){previous?.Clear();return;}
        transition=ChamberFx.Exchange(room,outgoing,boss,timing,previous);
        await Cmd.Wait(timing.Seconds(timing.Length));
        previous?.Clear();
    }

    internal void Activate()
    {
        if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree())return;
        var p=boss.Progress;
        if(room.GetCreatureNode(boss.Creature) is {} actor)
        {
            var sign=Mark(p.Room,true);
            if(sign==Sign.Clock)dial??=new RoomAura(actor,sign);
            else if(sign==Sign.Automaton)charge??=new RoomAura(actor,sign);
            else aura=new RoomAura(actor,sign);
            CombatSigns.Trigger(boss.Creature,sign);
        }
        if(boss.Progress.Room==Chamber.Heart && TowerFx.Speed<4)
        {
            // Reveal the label as the room's blood spiral reaches its center.
            // The preceding Artifact label has finished moving by then.
            var gain=room.CreateTween();
            gain.TweenInterval(.36);
            gain.TweenCallback(Callable.From(()=>{
                if(boss.Creature.IsAlive && CombatSigns.Find(boss.Creature,Sign.Heart)?.Model is CombatSignPower beat)
                    ArchitectSurge.ShowGain(beat,boss.Progress.Pulse);
            }));
        }
    }
}
