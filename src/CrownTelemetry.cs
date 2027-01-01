using System.Reflection;
using System.Text.Json;
using Godot;

namespace HeartLab;

// RitsuLib is optional. Bind once after all mod initializers, never load another
// mod's DLL, and give RitsuLib sole ownership of consent, queueing and transport.
internal static class CrownTelemetry
{
    private const string Id="HeartLab", Request="crown_balance_v1";
    private static bool attempted;
    private static Func<string,bool>? enabled;
    private static Action<string,string,IReadOnlyDictionary<string,object?>>? capture;

    internal static void Register()
    {
        if(attempted)return;
        attempted=true;
        try
        {
            using var stream=typeof(Entry).Assembly.GetManifestResourceStream("HeartLab.PostHog");
            if(stream==null)return;
            var runtime=AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a=>a.GetName().Name=="STS2-RitsuLib.Runtime");
            if(runtime==null)return;
            using var config=JsonDocument.Parse(stream);
            string? region=config.RootElement.GetProperty("region").GetString();
            string? token=config.RootElement.GetProperty("projectToken").GetString();
            if(region is not ("US" or "EU") || token==null ||
                !token.StartsWith("phc_",StringComparison.Ordinal) || token.Length<=4)
                throw new InvalidDataException();
            string host=region=="EU" ? "https://eu.i.posthog.com" : "https://us.i.posthog.com";
            Type Api(string name)=>runtime.GetType("STS2RitsuLib.Telemetry."+name,true)!;
            var adapter=Activator.CreateInstance(Api("PostHogTelemetryAdapter"),host,token);
            var applicantType=Api("TelemetryApplicant");
            var applicant=Activator.CreateInstance(applicantType)!;
            var requestType=Api("TelemetryRequest");
            var requests=Array.CreateInstance(requestType,1);
            string text=Words.Pick(
                $"向 PostHog（{region}）发送门扉和建筑师战报：本人角色、牌组、遗物、药水、进阶、人数、战果及分阶段数据。含匿名安装与会话标识、版本、系统和语言。不含再战。",
                $"Send Doormaker and Architect results to PostHog ({region}): your character, deck, relics, potions, ascension, party size, outcome and phase stats. Includes anonymous installation and session IDs, versions, OS and language. Excludes Rematches.");
            requests.SetValue(requestType.GetMethod("Custom",[typeof(string),typeof(string)])!
                .Invoke(null,[Request,text]),0);
            void Set(string name,object? value)=>applicantType.GetProperty(name)!.SetValue(applicant,value);
            Set("ApplicantId",Id);
            Set("OwnerModId",Id);
            Set("DisplayName",Words.Pick("第四幕：塔冠","Act IV: The Spire's Crown"));
            Set("Adapter",adapter);
            Set("Requests",requests);
            var client=Api("TelemetryApi").GetMethod("GetClient")!.Invoke(null,[Id]);
            var contract=Api("ITelemetryClient");
            var check=contract.GetMethod("IsEnabled")!.CreateDelegate<Func<string,bool>>(client);
            var send=contract.GetMethod("Capture")!
                .CreateDelegate<Action<string,string,IReadOnlyDictionary<string,object?>>>(client);
            Api("TelemetryRegistry").GetMethod("RegisterApplicant")!.Invoke(null,[applicant]);
            enabled=check;
            capture=send;
        }
        catch(Exception e){ Disable(e); }
    }

    internal static bool Allowed => enabled?.Invoke(Request)==true;

    internal static void Send(Dictionary<string,object?> fields)
    {
        // Recheck in case the player changed settings during combat.
        if(Allowed)capture?.Invoke("heartlab_combat",Request,fields);
    }

    internal static void Disable(Exception error)
    {
        enabled=null;
        capture=null;
        GD.Print($"[HeartLab] Optional telemetry disabled: {error.GetBaseException().GetType().Name}");
    }
}
