// Dependency-free test runner for Radium.Engine.
//
// Config and store tests always run. Tests that need the Windows hypervisor
// print SKIP when WHP is not available, so the runner never fails on a host
// without it.

using System.Diagnostics;
using System.IO;
using Radium.Engine;

static class Program
{
    private static int _failed;

    private static void Check(string name, Action action)
    {
        try
        {
            action();
            Console.WriteLine("PASS " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("FAIL " + name + ": " + ex.Message);
        }
    }

    private static void Equal<T>(T expected, T actual, string what = "value")
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"expected {what} '{expected}', got '{actual}'");
    }

    private static void Throws<T>(Action action, string expectedPart) where T : Exception
    {
        try
        {
            action();
        }
        catch (T ex)
        {
            if (expectedPart.Length > 0 && !ex.Message.Contains(expectedPart, StringComparison.OrdinalIgnoreCase))
                throw new Exception($"message '{ex.Message}' does not contain '{expectedPart}'");
            return;
        }
        catch (Exception ex)
        {
            throw new Exception($"expected {typeof(T).Name}, got {ex.GetType().Name}: {ex.Message}");
        }
        throw new Exception($"expected {typeof(T).Name}, nothing was thrown");
    }

    private static int Main()
    {
        string temp = Path.Combine(Path.GetTempPath(), "radium-engine-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);

        try
        {
            ConfigTests(temp);

            if (VirtualMachine.IsHypervisorAvailable(out string detail))
            {
                Console.WriteLine("WHP hypervisor present.");
                LifecycleTests(temp);
            }
            else
            {
                Console.WriteLine("SKIP WHP machine tests: " + detail);
            }
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch (IOException) { }
        }

        Console.WriteLine(_failed == 0 ? "All engine tests passed." : $"{_failed} test(s) failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void ConfigTests(string temp)
    {
        const string sample = """
        {
          "name": "Radium Test Machine",
          "architecture": "x86",
          "memory_mb": 256,
          "processors": 1,
          "backend": "WHP",
          "boot": {
            "type": "binary",
            "path": "boot.bin"
          }
        }
        """;

        Check("config parses the documented JSON", () =>
        {
            var config = VmConfig.Parse(sample);
            Equal("Radium Test Machine", config.Name, "name");
            Equal(256, config.MemoryMb, "memory_mb");
            Equal(1, config.Processors, "processors");
            Equal("WHP", config.Backend, "backend");
            Equal("binary", config.Boot.Type, "boot.type");
            Equal("boot.bin", config.Boot.Path, "boot.path");
            Equal("binary", config.BootOrder[0], "boot_order[0]");
        });

        Check("config saves and loads with snake_case field names", () =>
        {
            string path = Path.Combine(temp, "roundtrip.vm.json");
            var config = VmConfig.Parse(sample);
            config.Save(path);

            string json = File.ReadAllText(path);
            if (!json.Contains("\"memory_mb\"") || !json.Contains("\"boot_order\""))
                throw new Exception("JSON does not use snake_case field names: " + json);

            var loaded = VmConfig.Load(path);
            Equal("Radium Test Machine", loaded.Name, "name");
            Equal(256, loaded.MemoryMb, "memory_mb");
            Equal(Path.GetDirectoryName(path), loaded.SourceDirectory, "source folder");
            Equal(Path.Combine(temp, "boot.bin"), loaded.ResolveBootPath(), "resolved boot path");
        });

        Check("config rejects memory_mb 0", () =>
            Throws<InvalidOperationException>(() => { var c = VmConfig.Parse(sample); c.MemoryMb = 0; c.Validate(); }, "memory_mb"));

        Check("config rejects 2 processors (multiple are reserved)", () =>
            Throws<InvalidOperationException>(() => { var c = VmConfig.Parse(sample); c.Processors = 2; c.Validate(); }, "reserved"));

        Check("config rejects 0 processors", () =>
            Throws<InvalidOperationException>(() => { var c = VmConfig.Parse(sample); c.Processors = 0; c.Validate(); }, "processors must be 1"));

        Check("config rejects an unsupported backend", () =>
            Throws<InvalidOperationException>(() => { var c = VmConfig.Parse(sample); c.Backend = "KVM"; c.Validate(); }, "backend"));

        Check("config rejects an unknown boot order device", () =>
            Throws<InvalidOperationException>(() => { var c = VmConfig.Parse(sample); c.BootOrder = new List<string> { "floppy" }; c.Validate(); }, "boot_order"));

        Check("config rejects broken JSON", () =>
            Throws<InvalidOperationException>(() => VmConfig.Parse("{ not json"), "JSON"));

        Check("boot factory loads a binary source", () =>
        {
            var config = VmConfig.Parse(sample);
            config.SourceDirectory = temp;
            var source = BootSourceFactory.Create(config);
            Equal("binary", source.Kind, "kind");
            Equal(Path.Combine(temp, "boot.bin"), source.Description, "path");
        });

        Check("boot factory refuses disk images for now", () =>
        {
            var config = VmConfig.Parse(sample);
            config.Boot.Type = "disk";
            Throws<NotSupportedException>(() => BootSourceFactory.Create(config), "not implemented");
        });

        Check("boot factory refuses optical media for now", () =>
        {
            var config = VmConfig.Parse(sample);
            config.Boot.Type = "optical";
            Throws<NotSupportedException>(() => BootSourceFactory.Create(config), "not implemented");
        });

        Check("store keeps machines apart", () =>
        {
            var store = new VmStore(Path.Combine(temp, "machines"));
            store.Create("Radium Test Machine", 256);
            store.Create("Second Machine", 128);

            var names = store.List().Select(c => c.Name).ToArray();
            Equal(2, names.Length, "machine count");
            Equal("Radium Test Machine", names[0], "first machine");
            Equal("Second Machine", names[1], "second machine");
            Equal(128, store.Load("Second Machine").MemoryMb, "second machine memory");

            store.Delete("Second Machine");
            Equal(1, store.List().Count, "machine count after delete");
        });
    }

    private static void LifecycleTests(string temp)
    {
        const string message = "Hello from Radium guest!";

        string imagePath = Path.Combine(temp, "tiny.bin");
        File.WriteAllBytes(imagePath, TinyGuest.BuildMessageImage(message));

        string configPath = Path.Combine(temp, "test.vm.json");
        new VmConfig
        {
            Name = "Radium Test Machine",
            MemoryMb = 1,
            Processors = 1,
            Boot = new BootConfig { Type = "binary", Path = "tiny.bin" }
        }.Save(configPath);

        Check("tiny guest boots and reports its message", () =>
        {
            using var machine = VirtualMachine.Open(configPath);
            machine.Start();
            Equal(VmState.Stopped, machine.State, "state");
            Equal(message, machine.ReadGuestText(TinyGuest.OutputGpa, TinyGuest.MaxMessageLength), "guest output");
        });

        Check("inspect reports config and state", () =>
        {
            using var machine = VirtualMachine.Open(configPath);
            machine.Start();
            var info = machine.Inspect();
            Equal("Radium Test Machine", info.Name, "name");
            Equal(VmState.Stopped, info.State, "state");
            Equal(1, info.MemoryMb, "memory");
            Equal(1, info.Processors, "processors");
            if (!info.Boot.StartsWith("binary", StringComparison.Ordinal))
                throw new Exception("boot description: " + info.Boot);
            Equal("", info.LastError, "last error");
        });

        Check("reset boots the machine again", () =>
        {
            using var machine = VirtualMachine.Open(configPath);
            machine.Start();
            machine.Reset();
            Equal(VmState.Stopped, machine.State, "state after reset");
            Equal(message, machine.ReadGuestText(TinyGuest.OutputGpa, TinyGuest.MaxMessageLength), "guest output after reset");
        });

        Check("stop ends a spinning guest", () =>
        {
            var config = new VmConfig
            {
                Name = "Spin Machine",
                MemoryMb = 1,
                Processors = 1,
                Boot = new BootConfig { Type = "binary", Path = "(in memory)" }
            };

            byte[] spin = { 0xEB, 0xFE }; // jmp $
            using var machine = new VirtualMachine(config, new MemoryBootSource(spin, "spin loop"));

            var failure = default(Exception);
            var thread = new Thread(() =>
            {
                try { machine.Start(); }
                catch (Exception ex) { failure = ex; }
            })
            { IsBackground = true };
            thread.Start();

            var watch = Stopwatch.StartNew();
            while (machine.State != VmState.Running && watch.ElapsedMilliseconds < 5000 && failure == null)
                Thread.Sleep(10);

            Equal(VmState.Running, machine.State, "state while spinning");

            Throws<InvalidOperationException>(
                () => machine.ReadGuestText(0, 16), "stop the machine before reading");

            machine.Stop();

            if (!thread.Join(5000)) throw new Exception("the run did not end after Stop()");
            Equal(VmState.Stopped, machine.State, "state after stop");
            if (failure != null) throw new Exception("Start threw: " + failure.Message);
        });

        Check("stop on a machine that is not running does nothing", () =>
        {
            var config = new VmConfig
            {
                Name = "Idle Machine",
                MemoryMb = 1,
                Processors = 1,
                Boot = new BootConfig { Type = "binary", Path = "(in memory)" }
            };

            using var machine = new VirtualMachine(config, new MemoryBootSource(new byte[] { 0xF4 }));
            machine.Stop();
            Equal(VmState.Created, machine.State, "state");
        });

        Check("dispose during a run ends the run and frees memory", () =>
        {
            var config = new VmConfig
            {
                Name = "Disposed Machine",
                MemoryMb = 1,
                Processors = 1,
                Boot = new BootConfig { Type = "binary", Path = "(in memory)" }
            };

            var machine = new VirtualMachine(config, new MemoryBootSource(new byte[] { 0xEB, 0xFE }));
            var failure = default(Exception);
            var thread = new Thread(() =>
            {
                try { machine.Start(); }
                catch (Exception ex) { failure = ex; }
            })
            { IsBackground = true };
            thread.Start();

            var watch = Stopwatch.StartNew();
            while (machine.State != VmState.Running && watch.ElapsedMilliseconds < 5000 && failure == null)
                Thread.Sleep(10);

            Equal(VmState.Running, machine.State, "state while spinning");

            machine.Dispose();
            if (!thread.Join(5000)) throw new Exception("dispose did not end the run");
            Equal(VmState.Stopped, machine.State, "state after dispose");
            if (failure != null) throw new Exception("Start threw: " + failure.Message);
            Throws<InvalidOperationException>(
                () => machine.ReadGuestText(0, 16), "no guest memory");
        });

        Check("a missing boot image faults the machine", () =>
        {
            var config = new VmConfig
            {
                Name = "Broken Machine",
                MemoryMb = 1,
                Processors = 1,
                Boot = new BootConfig { Type = "binary", Path = "missing.bin" }
            };
            config.SourceDirectory = temp;

            using var machine = VirtualMachine.Create(config);
            Throws<FileNotFoundException>(() => machine.Start(), "boot image not found");
            Equal(VmState.Faulted, machine.State, "state");
            if (!machine.LastError.Contains("boot image not found", StringComparison.OrdinalIgnoreCase))
                throw new Exception("last error: " + machine.LastError);
        });

        Check("reset clears the error and boots again", () =>
        {
            string recoverPath = Path.Combine(temp, "recover.bin");
            File.Delete(recoverPath);

            var config = new VmConfig
            {
                Name = "Recovered Machine",
                MemoryMb = 1,
                Processors = 1,
                Boot = new BootConfig { Type = "binary", Path = "recover.bin" },
                SourceDirectory = temp
            };

            using var machine = VirtualMachine.Create(config);
            Throws<FileNotFoundException>(() => machine.Start(), "boot image not found");
            Equal(VmState.Faulted, machine.State, "state after failure");

            File.WriteAllBytes(recoverPath, TinyGuest.BuildMessageImage("recovered"));
            machine.Reset();
            Equal(VmState.Stopped, machine.State, "state after reset");
            Equal("", machine.LastError, "last error after reset");
            Equal("recovered", machine.ReadGuestText(TinyGuest.OutputGpa, TinyGuest.MaxMessageLength), "guest output");
        });
    }
}
