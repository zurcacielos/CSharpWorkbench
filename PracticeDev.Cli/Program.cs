using PracticeDev.Cli.Commands;
using PracticeDev.Cli.Services;

var storage = new StorageService();
var locator = new WorkspaceLocator(storage);
var testRunner = new DotnetTestRunner();
var app = new CliApplication(storage, locator, testRunner);

return app.Run(args);
