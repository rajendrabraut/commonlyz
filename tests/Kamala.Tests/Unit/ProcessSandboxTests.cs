using System.Diagnostics;
using Kamala.Infrastructure;
using Kamala.Infrastructure.Processes;
using Kamala.Tests.Integration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Kamala.Tests.Unit;

/// <summary>
/// Engine processes are confined by the OS (R-002). Uses the docengine Python as a stand-in engine, so these tests
/// need FILES_PYTHON (set by <c>pwsh eng/kamala.ps1 test</c> and in CI); without it they return early, unless
/// FILES_REQUIRE_ENGINES=1.
/// </summary>
public sealed class ProcessSandboxTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("files-sandbox-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static string? Python()
    {
        var python = Environment.GetEnvironmentVariable("FILES_PYTHON");
        if (!string.IsNullOrEmpty(python) && File.Exists(python))
            return python;
        if (ApiFactory.RequireEngines)
            throw new InvalidOperationException("FILES_PYTHON is required (FILES_REQUIRE_ENGINES=1) but not set.");
        return null;
    }

    private async Task<ProcessResult> Run(string python, string code, int memoryMb = 256)
    {
        using var runner = new ProcessRunner(
            Options.Create(new EngineOptions { MaxProcessMemoryMb = memoryMb }), NullLogger<ProcessRunner>.Instance);
        return await runner.RunAsync(python, ["-I", "-c", code], null, _dir, TimeSpan.FromSeconds(60), CancellationToken.None);
    }

    [Fact]
    public async Task Engine_memory_is_capped_by_the_os()
    {
        if (Python() is not { } python) return;

        var small = await Run(python, "b = bytearray(64 * 1024 * 1024); print('ok')");
        small.ExitCode.ShouldBe(0, small.StdErr);

        var big = await Run(python, "b = bytearray(512 * 1024 * 1024); print('ok')");
        big.ExitCode.ShouldNotBe(0);
        big.StdErr.ShouldContain("MemoryError");
    }

    [Fact]
    public async Task Engine_children_do_not_outlive_the_run()
    {
        // Windows only: a Job Object kills the whole tree when the run ends. Linux cannot find reparented children.
        if (!OperatingSystem.IsWindows() || Python() is not { } python) return;

        var result = await Run(python,
            "import subprocess, sys; d = subprocess.DEVNULL; "
            + "p = subprocess.Popen([sys.executable, '-c', 'import time; time.sleep(600)'], stdin=d, stdout=d, stderr=d); print(p.pid)");
        result.ExitCode.ShouldBe(0, result.StdErr);
        var childPid = int.Parse(result.StdOut.Trim(), System.Globalization.CultureInfo.InvariantCulture);

        ChildIsGone(childPid).ShouldBeTrue("the engine's child process outlived the run");
    }

    [Fact]
    public async Task Engine_cannot_write_core_dumps_or_huge_files()
    {
        if (!OperatingSystem.IsLinux() || Python() is not { } python) return;

        var result = await Run(python,
            "import resource as r; print(r.getrlimit(r.RLIMIT_CORE)[0], r.getrlimit(r.RLIMIT_FSIZE)[0], r.getrlimit(r.RLIMIT_DATA)[0])");
        result.ExitCode.ShouldBe(0, result.StdErr);
        result.StdOut.Trim().ShouldBe($"0 {2L * 1024 * 1024 * 1024} {256L * 1024 * 1024}");
    }

    private static bool ChildIsGone(int pid)
    {
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(5))
        {
            try
            {
                using var child = Process.GetProcessById(pid);
                if (child.HasExited)
                    return true;
            }
            catch (ArgumentException)
            {
                return true;
            }
            Thread.Sleep(100);
        }

        try
        {
            using var leftover = Process.GetProcessById(pid);
            leftover.Kill();
        }
        catch (ArgumentException)
        {
            return true;
        }
        return false;
    }
}
