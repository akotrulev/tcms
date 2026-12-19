namespace Tcms.Storage.UnitTests;

/// <summary>
/// A fresh directory per test, removed afterwards. Directories a test made read-only are handed back their write bit
/// first, or the clean-up could not remove what is inside them.
/// </summary>
public abstract class TempRoot
{
    private readonly List<string> locked = [];

    protected string Root { get; private set; } = string.Empty;

    [SetUp]
    public void CreateRoot() => Root = Directory.CreateTempSubdirectory("tcms-storage-").FullName;

    [TearDown]
    public void RemoveRoot()
    {
        foreach (var directory in locked)
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        locked.Clear();
        Directory.Delete(Root, recursive: true);
    }

    /// <summary>
    /// Takes the write bit off <paramref name="directory"/> (or every bit, with <paramref name="unreadable"/>). Run as
    /// root, that refuses nothing, so the test is inconclusive there rather than passing by being unable to fail.
    /// </summary>
    protected void Lock(string directory, bool unreadable = false)
    {
        Assume.That(Environment.UserName, Is.Not.EqualTo("root"), "root ignores the permission bits");
        locked.Add(directory);
        File.SetUnixFileMode(
            directory,
            unreadable ? UnixFileMode.None : UnixFileMode.UserRead | UnixFileMode.UserExecute);
    }

    protected static byte[] Bytes(string text) => System.Text.Encoding.UTF8.GetBytes(text);
}
