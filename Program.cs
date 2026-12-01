Console.WriteLine("Welcome to CSharpWorkbench!");
Console.WriteLine("---------------------------");
Console.WriteLine("Install the global PracticeDev CLI ('pd') once:");
Console.WriteLine("  .\\scripts\\install-cli.ps1   (Windows)");
Console.WriteLine("  ./scripts/install-cli.sh    (macOS/Linux)\n");

Console.WriteLine("Then run from ANY directory:");
Console.WriteLine("  pd status                   # Global progress, active JD coverage, and next command");
Console.WriteLine("  pd practice                 # Resume unfinished drill, or auto-start the next recommended drill");
Console.WriteLine("  pd check                    # Run practice tests and log rep + spaced-repetition date");
Console.WriteLine("  pd current                  # Show current unfinished drill (alias: pd drill)");
Console.WriteLine("  pd drill list               # List all catalog drills with copy/recall/twist reps");
Console.WriteLine("  pd jd list                  # List registered job descriptions\n");

Console.WriteLine("Run ALL solution tests:");
Console.WriteLine("  dotnet test\n");
