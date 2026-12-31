namespace DeviceTool.WFWattch2;

using Smart.CommandLine.Hosting;

public sealed class ExceptionFilter : ICommandFilter
{
    public async ValueTask ExecuteAsync(CommandContext context, CommandDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception e) when (e is SocketException or TimeoutException or InvalidOperationException)
        {
            await Console.Error.WriteLineAsync(e.Message);
            context.ExitCode = 1;
        }
    }
}
