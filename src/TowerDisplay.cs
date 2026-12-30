using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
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
    private Node2D? heart;
    private CanvasItem? alternate;
    private Node2D? transition;
    private ArchitectWard? field;
    private Tween? collapse;
    private float settle;

    internal TowerDisplay(TowerKeeper model, NCombatRoom combat, BackgroundAssets[] backgrounds)
    {
        boss = model;
        room = combat;
        scenes = backgrounds;
        if(room.Background!=null) ChangeScene(0,default);
        else Callable.From(()=>{ if(GodotObject.IsInstanceValid(room) && room.IsInsideTree()) ChangeScene(0,default); }).CallDeferred();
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
        Sign? next=p.Room==Chamber.Summit ? null : Mark(p.Room,p.DazeNext);
        if(active!=next)
        {
            if(active is {} old) CombatSigns.Remove(boss.Creature,old);
            active=next;
        }
        if(next is {} sign)CombatSigns.Show(boss.Creature,sign,Count(p));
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
        Chamber.Slime=>p.SlimeCountdown, Chamber.Automaton=>TowerProgress.CopperBonus,
        Chamber.Guardian=>TowerProgress.ShellDamage, Chamber.Hexaghost=>TowerProgress.BurnsPerAttack, _=>0
    };

    internal void Beat()
    {
        if(!GodotObject.IsInstanceValid(room))return;
        if(active is {} sign)CombatSigns.Trigger(boss.Creature,sign);
        aura?.Trigger();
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

    private void ChangeScene(int index,RoomTiming timing)
    {
        var original=room.Background;
        if(transition!=null && GodotObject.IsInstanceValid(transition))
        {
            transition.Hide();
            transition.QueueFree();
        }
        var outgoing=alternate ?? (CanvasItem?)heart ?? original;
        if (alternate!=null) { alternate.Hide(); alternate.QueueFree(); alternate=null; }
        var chamber=index==0 ? Chamber.Heart : boss.Progress.Route[index];
        if(index!=0 || heart==null)
        {
            try
            {
                if(ClassicRooms.Create(chamber) is {} view)
                {
                    ClassicRooms.Attach(view,original,room);
                    if(index==0)heart=view;
                    else alternate=view;
                }
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                GD.PushWarning($"HeartLab: 无法读取一代{chamber}房间，使用二代背景：{e.Message}");
            }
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
        current.Modulate=workshop && boss.Progress.Broken?new Color("85697c"):Colors.White;
        if(timing.Skip)return;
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
        if(!GodotObject.IsInstanceValid(room)) return;
        aura?.Clear();
        aura=null;
        var timing=RoomTiming.Break;
        ChangeScene(0,timing);
        if(!timing.Skip && transition!=null)
        {
            settle=timing.Seconds(1.43f);
            collapse=transition.CreateTween();
            collapse.TweenInterval(settle);
        }
        Refresh();
        if (room.GetCreatureNode(boss.Creature) is { } actor)
            field=new ArchitectWard(actor.Hitbox,timing);
    }

    internal void Deflect()
    {
        field?.Strike();
        CombatSigns.Trigger(boss.Creature,Sign.Ward);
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
        if(boss.Progress.Bar==TowerProgress.Bars)HeartLink.Pulse(room);
    }

    internal void Activate()
    {
        if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree())return;
        if(boss.Progress.Room!=Chamber.Collector && room.GetCreatureNode(boss.Creature) is {} actor)
            aura=new RoomAura(actor,Mark(boss.Progress.Room,true));
    }
}
