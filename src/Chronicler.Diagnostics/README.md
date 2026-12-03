# Chronicler.Diagnostics

Give your .NET library named diagnostic channels, route messages to a sink your
host controls, and guard invalid arguments. The package targets `netstandard2.1`
and `net10.0` and has no runtime package dependencies.

```bash
dotnet add package Chronicler.Diagnostics
```

```csharp
using System;
using Chronicler.Diagnostics;

var channel = new DiagnosticChannel("Buffer")
{
    MinimumLevel = DiagnosticLevel.Warning,
    Sink = static (in DiagnosticEvent entry) => Console.WriteLine(entry.Message)
};

int capacity = 128;
channel.Warn($"Buffer capacity reached {capacity}.");
```

With C# 10 or later, interpolated messages evaluate their arguments only when
the channel accepts the message. The guide covers lazy exception messages,
guards, and string overloads for older callers.

[Diagnostics and guards guide](https://mrdav30.github.io/Chronicler/guides/diagnostics.html)
·
[API reference](https://mrdav30.github.io/Chronicler/api/Chronicler.Diagnostics.html)
·
[Migration guide](https://github.com/mrdav30/Chronicler/blob/main/docs/MIGRATION.md)
