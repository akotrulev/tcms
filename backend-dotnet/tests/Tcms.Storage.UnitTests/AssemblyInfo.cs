using System.Runtime.Versioning;

// The suite sets Unix permission bits to make a root unwritable; it runs where the image runs, on Linux and macOS.
[assembly: UnsupportedOSPlatform("windows")]
