// Runs every *Tests class here that has `static int Run()` returning its number of failures. Arguments pick classes by name.
int bad = 0, ran = 0;
foreach (var t in System.Reflection.Assembly.GetExecutingAssembly().GetTypes())
{
    if (!t.Name.EndsWith("Tests") || args.Length > 0 && System.Array.IndexOf(args, t.Name) < 0) continue;
    if (t.GetMethod("Run", System.Type.EmptyTypes) is not { IsStatic: true } m || m.ReturnType != typeof(int)) continue;
    System.Console.WriteLine($"== {t.Name}"); ran++;
    try { bad += (int)m.Invoke(null, null)!; } catch (System.Reflection.TargetInvocationException e) { System.Console.WriteLine($"  FAIL {e.InnerException}"); bad++; }
}
System.Console.WriteLine(bad == 0 && ran > 0 ? "SETUP ALL PASS" : $"SETUP {bad} FAILED, {ran} classes"); return bad == 0 && ran > 0 ? 0 : 1;
