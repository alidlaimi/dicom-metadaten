using System.Text;
using Traceability;

// Run from the root of the repository, after all tests:
// dotnet run --project tools/Traceability             checks the results, docs/rueckverfolgbarkeit.md and README.md
// dotnet run --project tools/Traceability -- --update writes docs/rueckverfolgbarkeit.md and the key figures in README.md

Console.OutputEncoding = Encoding.UTF8;
return TraceabilityCheck.Run(Directory.GetCurrentDirectory(), args.Contains("--update"), Console.Out);
