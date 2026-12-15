namespace Forestry.Samples.StanForD.Transfers.Tests
{
    /// <summary>
    /// The repository the tests run in, for the masked samples and the READMEs
    /// </summary>
    public static class TestRepository
    {
        public static string Root { get; } = Find();

        private static string Find()
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                if (Directory.Exists(Path.Combine(folder.FullName, ".git")))
                {
                    return folder.FullName;
                }
            }

            throw new DirectoryNotFoundException("The repository was not found above the test's folder.");
        }
    }
}
