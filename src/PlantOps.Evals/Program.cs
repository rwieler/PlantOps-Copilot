using System.CommandLine;
using System.Diagnostics;
using PlantOps.Agent;
using PlantOps.Evals;

var model = new Option<string>("--model") { Description = "Ollama model to evaluate.", DefaultValueFactory = _ => "qwen3:8b" };
var ollama = new Option<string>("--ollama") { Description = "Ollama address.", DefaultValueFactory = _ => "http://localhost:11434" };
var output = new Option<string>("--output") { Description = "Directory for the results.", DefaultValueFactory = _ => Path.Combine("evals", "results") };
var root = new RootCommand("Asks the real model every question and scores the answers. Run it again to resume.") { model, ollama, output };
root.SetAction(async (parsed, cancellationToken) =>
{
    var name = parsed.GetValue(model)!;
    if (!Uri.TryCreate(parsed.GetValue(ollama), UriKind.Absolute, out var address))
    {
        Console.Error.WriteLine("--ollama must be an address such as http://localhost:11434.");
        return 1;
    }

    var directory = Directory.CreateDirectory(parsed.GetValue(output)!).FullName;
    var file = Path.Combine(directory, string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c == '.' ? c : '-')));
    var questions = EvalQuestion.Load(EvalQuestion.DefaultPath);
    var run = EvalRun.Resume(file + ".json", name, EvalRun.CurrentVersion(AppContext.BaseDirectory), DateTimeOffset.UtcNow);
    var chat = ChatModel.Ollama(address, name);
    using var client = chat.Client;
    var temporary = Directory.CreateTempSubdirectory("plantops-evals-");
    using var cleanup = new Cleanup(temporary);
    var database = Path.Combine(temporary.FullName, "evals.db");
    foreach (var question in questions.Where(q => run.Results.All(r => r.QuestionId != q.Id)))
    {
        var elapsed = Stopwatch.StartNew();
        Answer? answer = null;
        string? error = null;
        try
        {
            await using var server = await PlantServer.StartAsync(question.Scenario, database, address, null, cancellationToken);
            var investigator = new Investigator(
                chat, await server.ListToolsAsync(cancellationToken: cancellationToken), new InvestigatorOptions());
            answer = await investigator.InvestigateAsync(question.Question, cancellationToken: cancellationToken);
        }
        catch (InvestigationException ex) when (IsConnectionFailure(ex))
        {
            // Not an answer of the model, so it must not count as a wrong one.
            Console.Error.WriteLine($"Stopped at {question.Id}: {ex.Message} Run the same command again to resume.");
            return 1;
        }
        catch (InvestigationException ex)
        {
            error = ex.Message;
        }

        var result = new EvalResult(
            question.Id, question.Question, Scorer.Score(question, answer), Math.Round(elapsed.Elapsed.TotalSeconds, 1), answer, error);
        run = run with { Results = [.. run.Results, result] };
        run.Save(file + ".json");
        await File.WriteAllTextAsync(file + ".md", Report.Write(run), cancellationToken);
        Console.WriteLine($"{question.Id} {result.Seconds,5:0} s  {result.Score}  {error ?? answer!.Diagnosis}");
    }

    Console.WriteLine();
    Console.WriteLine(Report.Write(run));
    return 0;
});
return await root.Parse(args).InvokeAsync();

static bool IsConnectionFailure(Exception ex) =>
    ex is HttpRequestException || (ex.InnerException is not null && IsConnectionFailure(ex.InnerException));

internal sealed class Cleanup(DirectoryInfo directory) : IDisposable
{
    public void Dispose()
    {
        try
        {
            directory.Delete(recursive: true);
        }
        catch (IOException)
        {
            // A file still in use stays in the temporary directory of the system.
        }
    }
}
