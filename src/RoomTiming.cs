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
    internal static RoomTiming Break=>For(1.60f,.95f);
    internal static RoomTiming Arrival(bool final)=>final ? For(2.20f,1.30f) : For(1.45f,.90f);
    private static RoomTiming For(float normal,float fast)=>new(normal,
        SaveManager.Instance.PrefsSave.FastMode switch {
            FastModeType.Fast=>normal/fast, FastModeType.Instant=>0, _=>1
        });

    internal Tween Animate(Node node)=>node.CreateTween().SetSpeedScale(Rate);
    internal void Cue(Node owner,string name)
    {
        if(Rate>1)name+="-fast";
        using var file=typeof(RoomTiming).Assembly.GetManifestResourceStream("HeartLab.Chamber."+name)
            ?? throw new InvalidDataException(name);
        byte[] bytes=new byte[file.Length];
        file.ReadExactly(bytes);
        var clip=new AudioStreamPlayer{Name="ChamberSound",Bus="SFX",Stream=AudioStreamOggVorbis.LoadFromBuffer(bytes)};
        owner.AddChild(clip);
        clip.Finished+=clip.QueueFree;
        clip.Play();
    }
}
