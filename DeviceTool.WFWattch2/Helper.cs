namespace DeviceTool.WFWattch2;

using Smart.CommandLine.Hosting;

internal static class Helper
{
    public static IPAddress ResolveHost(string host)
    {
        if (IPAddress.TryParse(host, out var address))
        {
            return address;
        }

        return Dns.GetHostEntry(host).AddressList.OrderBy(static x => x.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault() ??
            throw new InvalidOperationException($"No address found. host=[{host}]");
    }

    public static void WriteResult(CommandContext context, bool result)
    {
        if (result)
        {
            Console.WriteLine("OK");
        }
        else
        {
            WriteFailure(context);
        }
    }

    public static void WriteFailure(CommandContext context)
    {
        Console.Error.WriteLine("Failed");
        context.ExitCode = 1;
    }
}
