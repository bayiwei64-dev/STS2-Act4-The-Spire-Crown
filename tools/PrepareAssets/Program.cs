using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

// Build-time only. Read the embedded data in a local copy of the same mod,
// never load the assembly or copy any of its code into the new build.
if (args.Length != 1 || !File.Exists("HeartLab.csproj"))
{
    Console.Error.WriteLine("From the repository root: dotnet run --project tools/PrepareAssets -- <path-to-HeartLab.dll>");
    return 1;
}

using var file = File.OpenRead(args[0]);
using var pe = new PEReader(file);
var metadata = pe.GetMetadataReader();
if (metadata.GetString(metadata.GetAssemblyDefinition().Name) != "HeartLab")
    throw new InvalidDataException("Expected the HeartLab mod, not the game DLL.");

var directory = pe.PEHeaders.CorHeader!.ResourcesDirectory;
var data = pe.GetSectionData(directory.RelativeVirtualAddress);
var embedded = metadata.ManifestResources
    .Select(metadata.GetManifestResource)
    .Where(item => item.Implementation.IsNil)
    .ToDictionary(item => metadata.GetString(item.Name));

var expected = new List<string> { "HeartLab.Art", "HeartLab.ArchitectMap" };
expected.AddRange(Enumerable.Range(1,4).Select(i => $"HeartLab.door_maker_placeholder_{i}.png"));
expected.AddRange(new[]{"eyes2","glowSpark","shine1","shoulder2"}.Select(id => "HeartLab.Finale."+id));
expected.AddRange(new[]{"forge","rend","systole"}.SelectMany(id => new[]{"HeartLab.Chamber."+id,"HeartLab.Chamber."+id+"-fast"}));
expected.AddRange(new[]{"HeartLab.Chamber.strengthen","HeartLab.Chamber.heartbeat"});
expected.AddRange(new[]{"defeat-1","defeat-2","defeat-3","defeat-4","defeat-hit","heart","summit","victory-hit","victory"}
    .Select(id => "HeartLab.Score."+id));

expected.AddRange(new[]{"donu.png","deca.png","Guardian.png","Guardian.json","Escapement.gdshader","Gilt.gdshader","Viscous.gdshader","Jaws.gdshader"}
    .Select(id => "HeartLab.Rotation."+id));

var missing = expected.Except(embedded.Keys).ToArray();
if (missing.Length != 0)
    throw new InvalidDataException("Incompatible release. Missing: " + string.Join(", ",missing));

var output = Directory.CreateDirectory(Path.Combine("obj","HeartLabAssets"));
foreach (var name in expected)
{
    int offset = checked((int)embedded[name].Offset);
    var reader = data.GetReader(offset, directory.Size - offset);
    var bytes = reader.ReadBytes(reader.ReadInt32());
    File.WriteAllBytes(Path.Combine(output.FullName,name+".bin"),bytes);
}
Console.WriteLine($"Prepared {expected.Count} resources for a local build.");
return 0;
