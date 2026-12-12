using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using var fs = File.OpenRead(args[0]);
using var pe = new PEReader(fs);
var md = pe.GetMetadataReader();
int n = 0;
foreach (var h in md.MethodDefinitions)
{
    var m = md.GetMethodDefinition(h);
    var imp = m.GetImport();
    if (imp.Module.IsNil) continue;
    var type = md.GetTypeDefinition(m.GetDeclaringType());
    Console.WriteLine($"{md.GetString(md.GetModuleReference(imp.Module).Name)}\t{md.GetString(type.Name)}\t{md.GetString(m.Name)}\t{md.GetString(imp.Name)}");
    n++;
}
Console.Error.WriteLine($"{n} imports");
