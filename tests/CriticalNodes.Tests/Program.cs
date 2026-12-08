using System.Diagnostics;

int failures = 0, checks = 0;
string samples = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/CriticalNodes.WinForms/Networks"));
void Check(string name, bool ok)
{
    checks++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
    if (!ok) failures++;
}
var timer = Stopwatch.StartNew();
try { CoreTests.Run(Check, samples); } catch (Exception ex) { Check("core test exception", false); Console.WriteLine(ex); }
try { FileTests.Run(Check, samples); } catch (Exception ex) { Check("file test exception", false); Console.WriteLine(ex); }
Console.WriteLine($"Checks: {checks}; failures: {failures}; duration: {timer.ElapsedMilliseconds} ms");
return failures == 0 ? 0 : 1;
