using System.CommandLine;
using System.Diagnostics;
using PlantOps.Agent;
using PlantOps.Domain;
using PlantOps.Storage;

var database = new Option<string>("--database")
{
    Description = "SQLite file shared with the MCP server.",
    DefaultValueFactory = _ => Setting("PLANTOPS_DATABASE") ?? PlantDatabase.DefaultPath,
    Recursive = true,
};

var root = new RootCommand("PlantOps Copilot: investigates alarms on a fictional bottling line.") { database };
root.Subcommands.Add(CreateAskCommand());
root.Subcommands.Add(CreateProposalsCommand());
return await root.Parse(args).InvokeAsync();

static string? Setting(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

Command CreateAskCommand()
{
    var question = new Argument<string>("question") { Description = "For example: \"Why did FILLER-03 stop?\"" };
    var scenario = new Option<string>("--scenario")
    {
        Description = "Simulated failure to investigate.",
        DefaultValueFactory = _ => Setting("PLANTOPS_SCENARIO") ?? "filler-low-fill",
    };
    var provider = new Option<string>("--provider")
    {
        Description = "Where the chat model runs: ollama or azure.",
        DefaultValueFactory = _ => Setting("PLANTOPS_PROVIDER") ?? "ollama",
    };
    provider.AcceptOnlyFromAmong("ollama", "azure");
    var model = new Option<string>("--model")
    {
        Description = "Ollama model or Azure deployment name.",
        DefaultValueFactory = _ => Setting("PLANTOPS_MODEL") ?? "qwen3:8b",
    };
    var ollama = new Option<string>("--ollama")
    {
        Description = "Ollama address, also used for the embeddings.",
        DefaultValueFactory = _ => Setting("PLANTOPS_OLLAMA") ?? "http://localhost:11434",
    };
    var azureEndpoint = new Option<string?>("--azure-endpoint")
    {
        Description = "For example https://NAME.openai.azure.com/openai/v1/. Signs in with 'az login'.",
        DefaultValueFactory = _ => Setting("PLANTOPS_AZURE_ENDPOINT"),
    };
    var timeout = new Option<int>("--timeout")
    {
        Description = "Time limit in seconds.",
        DefaultValueFactory = _ => 600,
    };
    timeout.Validators.Add(result =>
    {
        if (result.GetValueOrDefault<int>() is < 1 or > 3600)
        {
            result.AddError("--timeout must be between 1 and 3600.");
        }
    });
    var verbose = new Option<bool>("--verbose") { Description = "Show the server logs." };

    var command = new Command("ask", "Investigates a question and answers with evidence and sources.")
    {
        question, scenario, provider, model, ollama, azureEndpoint, timeout, verbose,
    };
    command.SetAction(async (parsed, cancellationToken) =>
    {
        try
        {
            using var telemetry = AgentTelemetry.Start();
            var ollamaAddress = Address(parsed.GetValue(ollama), "--ollama", Uri.UriSchemeHttp, Uri.UriSchemeHttps);
            var chat = parsed.GetValue(provider) == "azure"
                ? ChatModel.AzureOpenAI(Address(parsed.GetValue(azureEndpoint), "--azure-endpoint", Uri.UriSchemeHttps), parsed.GetValue(model)!)
                : ChatModel.Ollama(ollamaAddress, parsed.GetValue(model)!);
            using var client = chat.Client;
            var elapsed = Stopwatch.StartNew();
            await using var server = await PlantServer.StartAsync(
                parsed.GetValue(scenario)!,
                parsed.GetValue(database)!,
                ollamaAddress,
                parsed.GetValue(verbose) ? Console.Error.WriteLine : null,
                cancellationToken);
            var investigator = new Investigator(
                chat,
                await server.ListToolsAsync(cancellationToken: cancellationToken),
                new InvestigatorOptions { Timeout = TimeSpan.FromSeconds(parsed.GetValue(timeout)) });
            var answer = await investigator.InvestigateAsync(
                parsed.GetValue(question)!,
                step => Console.Error.WriteLine($"[{elapsed.Elapsed.TotalSeconds,4:0}s] {Terminal.Safe(step)}"),
                cancellationToken);

            Console.WriteLine();
            AnswerWriter.Write(answer, Console.Out);
            Console.Error.WriteLine($"{chat.Name}, {elapsed.Elapsed.TotalSeconds:0} s. Simulated data. Check before acting.");
            return 0;
        }
        catch (InvestigationException ex)
        {
            Console.Error.WriteLine(Terminal.Safe(ex.Message));
            return 1;
        }
    });
    return command;
}

static Uri Address(string? value, string option, params string[] schemes) =>
    Uri.TryCreate(value, UriKind.Absolute, out var address) && schemes.Contains(address.Scheme)
        ? address
        : throw new InvestigationException($"{option} needs an address that starts with {string.Join(" or ", schemes)}.");

Command CreateProposalsCommand()
{
    var command = new Command("proposals", "Reviews the actions proposed by the agent. Nothing is ever executed.");

    var all = new Option<bool>("--all") { Description = "Include decided proposals." };
    var list = new Command("list", "Lists pending proposals.") { all };
    list.SetAction((parsed, cancellationToken) => Review(parsed).ListAsync(parsed.GetValue(all), cancellationToken));
    command.Subcommands.Add(list);
    command.Subcommands.Add(CreateDecisionCommand("approve", "Approves a proposal.", ProposalStatus.Approved));
    command.Subcommands.Add(CreateDecisionCommand("reject", "Rejects a proposal.", ProposalStatus.Rejected));
    return command;
}

Command CreateDecisionCommand(string name, string description, ProposalStatus decision)
{
    var id = new Argument<long>("id") { Description = "Proposal number." };
    var command = new Command(name, description) { id };
    command.SetAction((parsed, cancellationToken) =>
        Review(parsed).DecideAsync(parsed.GetValue(id), decision, cancellationToken));
    return command;
}

ProposalReview Review(ParseResult parsed) => new(
    new SqliteProposalReviewer(PlantDatabase.Open(parsed.GetValue(database)!), TimeProvider.System),
    Console.In,
    Console.Out,
    interactive: !Console.IsInputRedirected && !Console.IsOutputRedirected,
    Environment.UserName);
