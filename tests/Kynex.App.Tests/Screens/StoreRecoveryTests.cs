using System;
using System.IO;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-050 and UPD-001 step 8: when the store does not open after an update, the app tells why, keeps the data, offers to
/// save the recovery copy and lets the user try again.
/// </summary>
public sealed class StoreRecoveryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kynex-recovery-view-").FullName;
    private readonly FakeBackupFiles _files = new();

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(StoreProblem.Unknown)]
    [InlineData(StoreProblem.UpdateFailed)]
    [InlineData(StoreProblem.LowStorage)]
    [InlineData(StoreProblem.NewerData)]
    public void EachProblemShowsOnlyItsText(StoreProblem problem)
    {
        StoreRecoveryViewModel model = new(new StoreRecovery(problem), _files);

        Assert.Equal(problem == StoreProblem.Unknown, model.IsUnknown);
        Assert.Equal(problem == StoreProblem.UpdateFailed, model.IsUpdateFailed);
        Assert.Equal(problem == StoreProblem.LowStorage, model.IsLowStorage);
        Assert.Equal(problem == StoreProblem.NewerData, model.IsNewerData);
    }

    [Fact]
    public async Task SaveCopiesTheRecoveryCopyToThePickedFile()
    {
        string copy = Path.Combine(_folder, "pre-migration.db");
        byte[] bytes = [1, 2, 3, 4, 5, 6, 7, 8];
        await File.WriteAllBytesAsync(copy, bytes, TestContext.Current.CancellationToken);
        StoreRecoveryViewModel model = new(new StoreRecovery(StoreProblem.UpdateFailed) { RecoveryCopyPath = copy }, _files);
        Assert.True(model.CanSaveCopy);

        await model.SaveCopyCommand.ExecuteAsync();

        Assert.Equal(bytes, _files.Saved);
        Assert.EndsWith(".db", _files.SuggestedName, StringComparison.Ordinal);
        Assert.True(model.IsCopySaved);
        Assert.False(model.IsCopyNotSaved);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(copy, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ACancelledPickerShowsNoResult()
    {
        string copy = Path.Combine(_folder, "pre-migration.db");
        await File.WriteAllBytesAsync(copy, [1, 2, 3], TestContext.Current.CancellationToken);
        _files.Cancels = true;
        StoreRecoveryViewModel model = new(new StoreRecovery(StoreProblem.UpdateFailed) { RecoveryCopyPath = copy }, _files);

        await model.SaveCopyCommand.ExecuteAsync();

        Assert.False(model.IsCopySaved);
        Assert.False(model.IsCopyNotSaved);
    }

    [Fact]
    public async Task ACopyThatCannotBeReadShowsThatItIsNotSaved()
    {
        StoreRecoveryViewModel model = new(new StoreRecovery(StoreProblem.UpdateFailed) { RecoveryCopyPath = Path.Combine(_folder, "missing.db") }, _files);

        await model.SaveCopyCommand.ExecuteAsync();

        Assert.False(model.IsCopySaved);
        Assert.True(model.IsCopyNotSaved);
    }

    [Fact]
    public void WithNoCopyAndNoRetryTheViewHasNoActions()
    {
        StoreRecoveryViewModel model = new(new StoreRecovery(StoreProblem.LowStorage), _files);

        Assert.False(model.CanSaveCopy);
        Assert.False(model.CanRetry);
        Assert.False(model.SaveCopyCommand.CanExecute(parameter: null));
    }

    [Fact]
    public void DataFromANewerVersionOffersNoRetry()
    {
        StoreRecoveryViewModel model = new(new StoreRecovery(StoreProblem.NewerData) { Retry = static () => { } }, _files);

        Assert.False(model.CanRetry);
        Assert.False(model.RetryCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task RetryAsksTheHostToOpenTheStoreAgain()
    {
        int retries = 0;
        StoreRecoveryViewModel model = new(new StoreRecovery(StoreProblem.LowStorage) { Retry = () => retries++ }, _files);
        Assert.True(model.CanRetry);

        await model.RetryCommand.ExecuteAsync();

        Assert.Equal(1, retries);
    }
}
