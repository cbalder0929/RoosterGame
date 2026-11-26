using System;

namespace RoosterGame
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            using var game = new ExampleGame();
            game.Run();
        }
    }
}
