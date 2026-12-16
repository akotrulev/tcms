using Tcms.ContractGen;

var root = BackendRoot.Find(Directory.GetCurrentDirectory(), File.Exists);
var yaml = await File.ReadAllTextAsync(Path.Combine(root, ContractPaths.OpenApi));
var code = await ContractModelGenerator.GenerateAsync(yaml, CancellationToken.None);
var output = Path.Combine(root, ContractPaths.Models);
await File.WriteAllTextAsync(output, code);
Console.WriteLine($"Wrote {output}");
