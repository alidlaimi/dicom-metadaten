using System.Text;
using Traceability;

// Run from the root of the repository, after all tests:
// dotnet run --project tools/Traceability             checks the results and docs/rueckverfolgbarkeit.md
// dotnet run --project tools/Traceability -- --update writes docs/rueckverfolgbarkeit.md

Console.OutputEncoding = Encoding.UTF8;
return TraceabilityCheck.Run(Directory.GetCurrentDirectory(), args.Contains("--update"), Console.Out);
