using System;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            return Runner.Run(CoreCases.All, args);
        }
    }
}
