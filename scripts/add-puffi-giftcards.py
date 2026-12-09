#!/usr/bin/env python3
from pathlib import Path
import sys

ROOT = Path.cwd()
FILE = ROOT / 'src/Api/Program.cs'

if not FILE.is_file():
    print('Error: run this script from the GiftCard-Microservices root directory.')
    raise SystemExit(1)

original = FILE.read_bytes()
try:
    source = original.decode('utf-8-sig')
except UnicodeDecodeError:
    print('Error: Program.cs is not UTF-8 encoded.')
    raise SystemExit(1)

if 'var puffiCatalog = new (string Name, decimal AmountUsd)[]' in source:
    print('Puffi sample catalog has already been installed. No files changed.')
    raise SystemExit(0)

newline = '\r\n' if b'\r\n' in original else '\n'
anchor = '''        app.Logger.LogInformation(
            "Development catalog product ID: {ProductId}",
            demo.ProductId);
    }
}'''.replace('\n', newline)

replacement = '''        app.Logger.LogInformation(
            "Development catalog product ID: {ProductId}",
            demo.ProductId);
    }

    var puffiCatalog = new (string Name, decimal AmountUsd)[]
    {
        ("Moonlight Gaming", 50m),
        ("The Little Treat", 25m),
        ("Cloud Nine Studio", 75m),
        ("Cozy Coffee", 20m),
        ("Play More Pass", 35m),
        ("Sweet Shopping", 100m),
        ("Lavender Dream", 25m),
        ("Peachy Love", 50m),
        ("Minty Wish", 75m),
        ("Golden Glow", 100m),
        ("Cherry Pop", 15m),
        ("Bunny Bloom", 40m)
    };

    var existingNames = new HashSet<string>(
        (await products.GetAllAsync()).Select(p => p.Name),
        StringComparer.OrdinalIgnoreCase);

    foreach (var (name, amountUsd) in puffiCatalog)
    {
        if (!existingNames.Add(name))
        {
            continue;
        }

        await catalog.CreateAsync(name, amountUsd, amountUsd);

        app.Logger.LogInformation(
            "Puffi sample product created: {ProductName}",
            name);
    }
}'''.replace('\n', newline)

if source.count(anchor) != 1:
    print('Error: the expected Development bootstrap block was not found.')
    print('Program.cs was not changed. Send me the current file to adapt it.')
    raise SystemExit(1)

updated = source.replace(anchor, replacement, 1)
FILE.write_bytes((b'\xef\xbb\xbf' if original.startswith(b'\xef\xbb\xbf') else b'') + updated.encode('utf-8'))
print('Updated: src/Api/Program.cs')
print('Added 12 idempotent Puffi demo products to the Development bootstrap.')
print('Next: dotnet run --project src/Api --launch-profile http')
