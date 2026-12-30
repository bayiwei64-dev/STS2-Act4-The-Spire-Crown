using Godot;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace HeartLab;

// All keyframes are in normal-mode seconds. Fast cues have their own mix,
// so time compression doesn't pitch up the impacts or the two heartbeats.
internal readonly record struct RoomTiming(float Length,float Rate)
{
    internal bool Skip=>Rate==0;
    internal float Seconds(float at)=>Skip ? 0 : at/Rate;
    internal static RoomTiming Break=>For(2.50f,1.60f);
    internal static RoomTiming Arrival(bool final)=>final ? For(5f,3.50f) : For(2.40f,1.60f);
    internal const float Collapse=1.10f, Floor=1.80f, Surge=4.04f;
    // Keep the two beats almost a second apart even when gestures speed up.
    internal float FirstBeat=>Rate>1 ? .32f*Rate : .46f;
    internal float SecondBeat=>FirstBeat+.98f*Rate;
    private static RoomTiming For(float normal,float fast)=>new(normal,
        SaveManager.Instance.PrefsSave.FastMode switch {
            FastModeType.Fast=>normal/fast, FastModeType.Instant=>0, _=>1
        });

    internal Tween Animate(Node node)=>node.CreateTween().SetSpeedScale(Rate);
    internal static AudioStreamOggVorbis LoadCue(string name)
    {
        using var file=typeof(RoomTiming).Assembly.GetManifestResourceStream("HeartLab.Chamber."+name)
            ?? throw new InvalidDataException(name);
        byte[] bytes=new byte[file.Length];
        file.ReadExactly(bytes);
        return AudioStreamOggVorbis.LoadFromBuffer(bytes);
    }

    internal void Cue(Node owner,string name)
    {
        var clip=new AudioStreamPlayer{Name="ChamberSound",Bus="SFX",Stream=LoadCue(Rate>1?name+"-fast":name)};
        owner.AddChild(clip);
        clip.Finished+=clip.QueueFree;
        clip.Play();
    }
}
