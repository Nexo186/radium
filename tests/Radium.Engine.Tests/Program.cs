using Radium.Engine;

static class Program
{
    static int Main()
    {
        const string message = "Hello from Radium guest!";

        if (!TinyGuest.IsHypervisorPresent(out string detail))
        {
            Console.WriteLine("SKIP WHP tiny guest: " + detail);
            return 0;
        }
        Console.WriteLine("WHP hypervisor present.");

        try
        {
            string output = TinyGuest.RunMessage(message);
            Console.WriteLine("Guest output: " + output);
            if (output == message)
            {
                Console.WriteLine("PASS WHP tiny guest boots and reports its message.");
                return 0;
            }
            Console.WriteLine($"FAIL expected '{message}', got '{output}'.");
            return 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL WHP tiny guest: " + ex.Message);
            return 1;
        }
    }
}
