using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SimPlanet.Saving;
using Xunit;

// The guard on the save (docs/DECISIONS.md 77). Every field of every class in the sim is listed in state_fields.txt. A new one
// fails here until it has been looked at: instance fields are saved by themselves, but a static is not (SimState must carry it),
// nor is a subscription (Begin must make it). Then rewrite the list:
//   $env:HEXZOOM_WRITE_STATE_FIELDS = 1; dotnet test dotnet/HexZoom.Net.sln --filter StateGuard
public class StateGuardTests
{
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    private static string ListFile => Path.Combine(TestWorld.SimDirectory, "Tests", "state_fields.txt");

    private static IEnumerable<string> Now()
    {
        foreach (Assembly assembly in new[] { typeof(MapData).Assembly, typeof(RaceManager).Assembly, typeof(HistorySession).Assembly })
        foreach (Type type in assembly.GetTypes())
        {
            if (type.IsEnum || type.Namespace == "SimPlanet.Saving" || type.Name.Contains('<') || type.IsDefined(typeof(CompilerGeneratedAttribute))) continue;
            foreach (FieldInfo f in type.GetFields(Declared))
            {
                if (f.IsLiteral) continue;
                string how = f.IsStatic ? (f.IsInitOnly ? "static readonly" : "STATIC") : typeof(Delegate).IsAssignableFrom(f.FieldType) ? "subscription" : "field";
                yield return $"{type.FullName}.{GraphRules.NameOf(f)} : {how} {Short(f.FieldType)}";
            }
        }
    }

    private static string Short(Type t) =>
        t.IsGenericType ? t.Name.Split('`')[0] + "<" + string.Join(",", t.GetGenericArguments().Select(Short)) + ">" : t.Name;

    [Fact]
    public void No_state_has_been_added_without_being_looked_at()
    {
        var now = Now().OrderBy(l => l, StringComparer.Ordinal).ToList();
        if (Environment.GetEnvironmentVariable("HEXZOOM_WRITE_STATE_FIELDS") == "1") File.WriteAllLines(ListFile, now);
        var listed = File.ReadAllLines(ListFile);
        var added = now.Except(listed).ToList();
        var gone = listed.Except(now).ToList();
        Assert.True(added.Count == 0 && gone.Count == 0,
            "The sim's fields have changed. For each: a new STATIC must be carried by SimState (or be no part of a history), a new subscription "
            + "made by PlanetHistory.Begin; a renamed or removed field needs a line in SaveMigrations.Current() so older saves still read. Then rewrite "
            + "Tests/state_fields.txt (HEXZOOM_WRITE_STATE_FIELDS=1).\nNew:\n  " + string.Join("\n  ", added) + "\nGone:\n  " + string.Join("\n  ", gone));
    }
}
