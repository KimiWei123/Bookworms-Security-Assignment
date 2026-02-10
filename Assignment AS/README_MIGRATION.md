Run these commands to create and apply the EF migration for PasswordHistories:

1) From project directory (where .csproj is):

 dotnet tool install --global dotnet-ef --version8.*
 dotnet ef migrations add AddPasswordHistory
 dotnet ef database update

Secrets management
- Use user-secrets for local development (recommended):
 dotnet user-secrets init
 dotnet user-secrets set "Smtp:Pass" "your-smtp-password"
 dotnet user-secrets set "GoogleReCaptcha:SecretKey" "your-secret"

- Use environment variables in production. Replace ':' with '__' in env names:
 e.g. GoogleReCaptcha__SecretKey and Smtp__Pass

Notes:
- Ensure Microsoft.EntityFrameworkCore.Tools is referenced if you run migrations from CLI.
- Do not commit secrets to source control.