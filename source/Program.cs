using System;
using UuidGenerator.UI;
using WUH.Shared;

namespace UuidGenerator
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args) => UtilityForm.RunApp("UUID Generator", () => new MainForm());
    }
}
