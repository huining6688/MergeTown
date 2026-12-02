namespace UnityEngine
{
    public static class Debug
    {
        public static void LogException(System.Exception ex)
        {
            System.Console.WriteLine("[UnityEngine.Debug] " + ex.Message);
        }
    }
}
