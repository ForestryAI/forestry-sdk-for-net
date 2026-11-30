// The Harvesting sample (StanForD spec 002, contracts/harvesting-sample.md): masked Harvesting documents to stems
// and logs as JSON Lines
//
//   dotnet run --project samples/stanford/harvesting/src -- [--cap <n>] [--contract <masked number>] [--output <folder>] [--documents <folder>]
using Forestry.Samples.StanForD.Harvesting;

return HarvestingSample.Run(args, Console.Out);
