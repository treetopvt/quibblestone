// ----------------------------------------------------------------------------
//  AzuriteFact - a [Fact] that needs local table storage (Azurite on its default port).
//  Skipped unless QUIBBLESTONE_TEST_AZURITE=1, which CI sets. The connection is always
//  the local emulator, so these specs can never reach a real storage account.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Tests.Retention;

public sealed class AzuriteFactAttribute : FactAttribute
{
    public const string ConnectionString = "UseDevelopmentStorage=true";

    public AzuriteFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("QUIBBLESTONE_TEST_AZURITE") != "1")
        {
            Skip = "Needs Azurite: start it and set QUIBBLESTONE_TEST_AZURITE=1.";
        }
    }
}
