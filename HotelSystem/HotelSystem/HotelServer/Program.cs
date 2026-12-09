namespace HotelServer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new ServerForm());
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "Hotel Server startup error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
