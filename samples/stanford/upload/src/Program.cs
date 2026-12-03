// The upload sample (ADX spec 001, quickstart.md): masked Harvesting documents to a Blob Storage container, signed in as you
//
//   dotnet run --project samples/stanford/upload/src -- --container <url> [--count <n>] [--contract <masked number>] [--documents <folder>]
using Azure.Identity;
using Forestry.Samples.StanForD.Upload;

return await UploadSample.RunAsync(args, Console.Out, new DefaultAzureCredential());
