from pathlib import Path

root = Path(__file__).resolve().parents[1]
path = root / 'src/Api/Program.cs'

if not path.is_file():
    raise SystemExit('Run this script from a copy of the Puffi package placed in the GiftCard-Microservices repository root.')

source = path.read_text(encoding='utf-8-sig')
if 'app.UseDefaultFiles();' in source and 'app.UseStaticFiles();' in source:
    print('ASP.NET Core static file middleware is already configured.')
    raise SystemExit(0)

anchor = 'app.UseHttpsRedirection();'
if source.count(anchor) != 1:
    raise SystemExit('Could not locate app.UseHttpsRedirection(); safely. Do not modify Program.cs automatically.')

insertion = '\n'
if 'app.UseDefaultFiles();' not in source:
    insertion += '\napp.UseDefaultFiles();'
if 'app.UseStaticFiles();' not in source:
    insertion += '\napp.UseStaticFiles();'

source = source.replace(anchor, anchor + insertion, 1)
path.write_text(source, encoding='utf-8')
print('Enabled Puffi static files in src/Api/Program.cs.')
