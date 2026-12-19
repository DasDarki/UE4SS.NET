using UE4SS;

namespace DeveloperTools;

internal sealed class TestReport(string path, Log log) : IDisposable
{
    private readonly StreamWriter _writer = new(path) { AutoFlush = true };
    private int _passed;
    private int _failed;
    private int _skipped;

    public async Task RunAsync(string name, Func<Task<string>> test)
    {
        _writer.WriteLine($"RUN  {name}");
        try
        {
            var details = await test();
            _passed++;
            Write("PASS", name, details);
        }
        catch (TestSkippedException exception)
        {
            _skipped++;
            Write("SKIP", name, exception.Message);
        }
        catch (Exception exception)
        {
            _failed++;
            Write("FAIL", name, exception.ToString());
        }
    }

    public void Dispose()
    {
        Write("DONE", "Self test", $"{_passed} passed, {_failed} failed, {_skipped} skipped");
        _writer.Dispose();
    }

    private void Write(string result, string name, string details)
    {
        var line = $"{result} {name}: {details}";
        _writer.WriteLine(line);
        log.Info(line);
    }
}

internal sealed class TestSkippedException(string reason) : Exception(reason);
