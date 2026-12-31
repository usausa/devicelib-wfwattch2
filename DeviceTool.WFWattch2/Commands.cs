// ReSharper disable AutoPropertyCanBeMadeGetOnly.Global
// ReSharper disable ClassNeverInstantiated.Global
// ReSharper disable MemberCanBeProtected.Global
// ReSharper disable MemberCanBePrivate.Global
namespace DeviceTool.WFWattch2;

using DeviceLib.WFWattch2;

using Smart.CommandLine.Hosting;

public static class CommandBuilderExtensions
{
    public static void AddCommands(this ICommandBuilder commands)
    {
        commands.AddCommand<MeasureCommand>();
        commands.AddCommand<RelayOnCommand>();
        commands.AddCommand<RelayOffCommand>();
    }
}

// Measure
[Command("measure", "Measure")]
public sealed class MeasureCommand : ICommandHandler
{
    [Option<string>("--host", "-h", Description = "Host", Required = true)]
    public string Host { get; set; } = default!;

    public async ValueTask ExecuteAsync(CommandContext context)
    {
        using var client = new WattchClient(Helper.ResolveHost(Host));
        await client.ConnectAsync(context.CancellationToken).ConfigureAwait(false);

        if (await client.UpdateAsync(context.CancellationToken).ConfigureAwait(false))
        {
            Console.WriteLine($"DateTime : {client.LastUpdate:yyyy/MM/dd HH:mm:ss}");
            Console.WriteLine($"Power    : {client.Power:F2}");
            Console.WriteLine($"Voltage  : {client.Voltage:F2}");
            Console.WriteLine($"Current  : {client.Current * 1000.0:F0}");
        }
        else
        {
            Helper.WriteFailure(context);
        }
    }
}

// Relay on
[Command("on", "Relay on")]
public sealed class RelayOnCommand : ICommandHandler
{
    [Option<string>("--host", "-h", Description = "Host", Required = true)]
    public string Host { get; set; } = default!;

    public async ValueTask ExecuteAsync(CommandContext context)
    {
        using var client = new WattchClient(Helper.ResolveHost(Host));
        await client.ConnectAsync(context.CancellationToken).ConfigureAwait(false);
        var result = await client.RelayOnAsync(context.CancellationToken).ConfigureAwait(false);

        Helper.WriteResult(context, result);
    }
}

// Relay off
[Command("off", "Relay off")]
public sealed class RelayOffCommand : ICommandHandler
{
    [Option<string>("--host", "-h", Description = "Host", Required = true)]
    public string Host { get; set; } = default!;

    public async ValueTask ExecuteAsync(CommandContext context)
    {
        using var client = new WattchClient(Helper.ResolveHost(Host));
        await client.ConnectAsync(context.CancellationToken).ConfigureAwait(false);
        var result = await client.RelayOffAsync(context.CancellationToken).ConfigureAwait(false);

        Helper.WriteResult(context, result);
    }
}
