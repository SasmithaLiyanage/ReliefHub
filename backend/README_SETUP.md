# ReliefHub backend setup (Windows)

1. Empty your current `backend` folder (default Web API project: bin, obj, Controllers, Program.cs, backend.csproj, backend.slnx ...).
   Do NOT delete the `.git` folder that sits above it.
2. Extract this zip INTO that folder, so you see:
   backend/ReliefHub.Domain, ReliefHub.Application, ReliefHub.Infrastructure, ReliefHub.Api, ReliefHub.Tests, setup.ps1
3. Open PowerShell in `backend` and run:   .\setup.ps1
4. Create the first migration (after Copilot prompts add the entities, or now for Users/Audit only):
   dotnet ef migrations add Initial -p ReliefHub.Infrastructure -s ReliefHub.Api -o Persistence/Migrations
5. In Visual Studio use File > Open > Project/Solution and pick backend/ReliefHub.slnx (or .sln).
   Do NOT use "Open Folder", otherwise Copilot only sees one project.
6. Run:  dotnet run --project ReliefHub.Api    -> Swagger at http://localhost:5100/swagger
Demo users (password Demo@12345): citizen@, coordinator@, case@, logistics@, shelter@, volunteer@, donor@, partner@, admin@  (@reliefhub.org)
