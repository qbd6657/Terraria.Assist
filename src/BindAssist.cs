using Mono.Cecil;
using System.Linq;
public class BindAssist
{
    public static void Main(string[] args)
    {
        byte[] result;
        using(var module=ModuleDefinition.ReadModule(args[0]))
        using(var output=new System.IO.MemoryStream())
        {
            module.AssemblyReferences.Single(r=>r.Name=="Terraria").Name="Terraria.Assisted";
            module.Write(output);result=output.ToArray();
        }
        System.IO.File.WriteAllBytes(args[0],result);
    }
}
