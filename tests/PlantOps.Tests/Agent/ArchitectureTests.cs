using PlantOps.Agent;
using PlantOps.McpServer;

namespace PlantOps.Tests.Agent;

public class ArchitectureTests
{
    [Fact]
    public void Agent_reaches_plant_data_only_through_the_mcp_server()
    {
        var references = typeof(Investigator).Assembly.GetReferencedAssemblies().Select(a => a.Name);

        Assert.DoesNotContain(references, name => name is "PlantOps.McpServer" or "PlantOps.Simulator" or "PlantOps.Rag");
    }

    [Fact]
    public void Server_code_never_mentions_the_proposal_reviewer()
    {
        // Reads the type names stored in the compiled server.
        using var stream = File.OpenRead(typeof(PlantTools).Assembly.Location);
        using var file = new System.Reflection.PortableExecutable.PEReader(stream);
        var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(file);
        var names = metadata.TypeReferences.Select(t => metadata.GetString(metadata.GetTypeReference(t).Name)).ToList();

        Assert.Contains("IProposalRecorder", names);
        Assert.DoesNotContain(names, n => n.Contains("ProposalReview", StringComparison.Ordinal));
    }
}
