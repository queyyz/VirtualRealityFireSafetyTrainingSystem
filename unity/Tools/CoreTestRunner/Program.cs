using System;
using VRFireSafety.Tests;

// Stand-alone runner for the core rules, for machines without Unity.
// Build and run with Tools/CoreTestRunner/run-tests.ps1 (uses the .NET Framework csc.exe, C# 5).
public static class Program
{
    public static int Main()
    {
        int failed = 0;
        int total = 0;
        foreach (var check in CoreScenarioChecks.All())
        {
            total++;
            try
            {
                check.Value();
                Console.WriteLine("PASS  " + check.Key);
            }
            catch (Exception e)
            {
                failed++;
                Console.WriteLine("FAIL  " + check.Key + " :: " + e.Message);
            }
        }
        Console.WriteLine();
        Console.WriteLine((total - failed) + "/" + total + " checks passed");
        return failed == 0 ? 0 : 1;
    }
}
