// The Forwarding sample (StanForD spec 004, contracts/forwarding-sample.md): what lies at each landing in the masked
// Forwarding documents, with partial loads and object ends as JSON Lines
//
//   dotnet run --project samples/stanford/forwarding/src -- [--contract <masked number>] [--output <folder>] [--documents <folder>]
using Forestry.Samples.StanForD.Forwarding;

return ForwardingSample.Run(args, Console.Out);
