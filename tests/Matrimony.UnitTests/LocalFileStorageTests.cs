using Matrimony.Application.Abstractions;
using Matrimony.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace Matrimony.UnitTests;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "matrimony-tests-" + Guid.NewGuid().ToString("N"));
    private readonly LocalFileStorage _storage;

    public LocalFileStorageTests()
    {
        _storage = new LocalFileStorage(Options.Create(new StorageOptions { LocalRootPath = _dir }), _dir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task Saves_then_reads_back_content_and_type()
    {
        await _storage.SaveAsync("photos/u1/a.jpg", new MemoryStream([1, 2, 3]), "image/jpeg");

        var file = await _storage.OpenReadAsync("photos/u1/a.jpg");

        Assert.NotNull(file);
        Assert.Equal("image/jpeg", file!.ContentType);
        using var ms = new MemoryStream();
        await file.Content.CopyToAsync(ms);
        file.Content.Dispose();
        Assert.Equal([1, 2, 3], ms.ToArray());
    }

    [Fact]
    public async Task Missing_file_returns_null()
        => Assert.Null(await _storage.OpenReadAsync("photos/none.jpg"));

    [Theory]
    [InlineData("../escape.jpg")]
    [InlineData("photos/../../escape.jpg")]
    public async Task Keys_outside_the_root_are_rejected(string key)
        => await Assert.ThrowsAsync<ArgumentException>(() => _storage.SaveAsync(key, new MemoryStream([1]), "image/jpeg"));

    [Fact]
    public async Task Delete_removes_the_file()
    {
        await _storage.SaveAsync("photos/u1/b.jpg", new MemoryStream([9]), "image/jpeg");
        await _storage.DeleteAsync("photos/u1/b.jpg");
        Assert.Null(await _storage.OpenReadAsync("photos/u1/b.jpg"));
    }
}
