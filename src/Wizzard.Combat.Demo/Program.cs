using System.Globalization;
using Wizzard.Combat.Core;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var match = new TrainingMatch();

if (args is ["--help"] or ["-h"])
{
    Console.WriteLine("Usage: dotnet run --project src/Wizzard.Combat.Demo [-c Release] -- [--replay path]");
    Console.WriteLine("Replay: one 'ticks distance-mm [tap|arc|slip]' batch per line. Blank lines and # comments allowed.");
    return 0;
}

try
{
    if (args is ["--replay", var file])
    {
        var lineNumber = 0;
        foreach (var raw in File.ReadLines(file))
        {
            lineNumber++;
            var line = raw.Split('#', 2)[0].Trim();
            if (line.Length == 0)
                continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is < 2 or > 3 ||
                !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
                ticks is < 1 or > TrainingMatch.MaxBatchTicks ||
                !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var distance) ||
                (parts.Length == 3 && parts[2] is not (TrainingAbility.Light or TrainingAbility.Heavy or TrainingAbility.Evade)))
                throw new FormatException($"Invalid replay batch on line {lineNumber}.");
            Run(ticks, distance, parts.Length == 3 ? parts[2] : null);
        }
    }
    else if (args.Length == 0)
    {
        Run(12, 1475, TrainingAbility.Light);
        Run(44, 1500, TrainingAbility.Heavy);
        Run(24, 1080, TrainingAbility.Evade);
        Run(54, 1850, TrainingAbility.Heavy);
        Run(16, 1450, TrainingAbility.Light);
        Run(50, 980, TrainingAbility.Heavy);
    }
    else
    {
        throw new FormatException("Expected no arguments or '--replay path'. Use '--help' for the replay format.");
    }
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

Console.WriteLine("Recent events (bounded to the most recent 64):");
foreach (var entry in match.RecentEvents)
    Console.WriteLine($"  {entry.Tick,4}  #{entry.ActorId}  {entry.Kind,-12} {entry.Detail}");
Console.WriteLine($"Final tick={match.Tick}; player={match.Player.Health} HP/{match.Player.Stamina} stamina; dummy={match.Opponent.Health} HP.");
return 0;

void Run(int ticks, int distance, string? action)
{
    if (action is not null)
        Console.WriteLine($"Input {match.Tick,4}: {action} accepted={match.QueuePlayer(action)}");
    match.Advance(ticks, distance);
}
