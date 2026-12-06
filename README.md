# StreamingWeb — Digital Subscription Manager

A Spanish-language ASP.NET Core Razor Pages application for managing digital subscriptions, customers, renewals and payment tracking. Intended for authorized subscription management in accordance with provider terms.

## Features
- Customer and subscription records
- Platform catalog and sales management
- Renewal reminders, payment tracking and reports
- Administrator authentication with ASP.NET Core Identity
- Protection of stored account credentials using ASP.NET Core Data Protection

## Technology
C#, .NET 10, Razor Pages, Entity Framework Core, SQL Server, Bootstrap and JavaScript.

## Local development (Windows)
1. Install the .NET 10 SDK and SQL Server Express LocalDB (or another SQL Server instance).
2. From the project directory, run `dotnet restore`.
3. Configure a NEW empty database if not using the default LocalDB demo connection. Store private connection strings using `dotnet user-secrets set "ConnectionStrings:DefaultConnection" "YOUR_LOCAL_CONNECTION_STRING"` or the `ConnectionStrings__DefaultConnection` environment variable. Never commit real secrets.
4. Install a compatible EF Core CLI (`dotnet tool install --global dotnet-ef --version 10.0.12` if needed), then run `dotnet ef database update`.
5. Execute `Database/AdditionalTables.sql` against the NEW demo database with SQL Server Management Studio. This supplemental schema was reconstructed from source queries and has not been tested; review before use.
6. Run `dotnet run --launch-profile https` (trust the development HTTPS certificate if needed with `dotnet dev-certs https --trust`). Open the displayed local HTTPS address and visit `/SetupAdmin` to create the initial administrator with your own strong password. The default username is `admin`; no password is distributed. Setup is restricted to local development with an empty user table.

## Privacy and security
This publication copy excludes the original database connection, uploaded platform images, compiled output, private IDE files, legacy machine paths and business-specific historical reporting adjustments. No production database or encryption key store is included. Use synthetic data in development. Do not connect this copy to your existing production database: its data-protection discriminator differs. The application has not been built, run or security-audited as part of this cleanup. Review HTTPS and deployment configuration before any public hosting.

## License and contribution
The project owner must choose and add an appropriate open-source license before representing this repository as open source. Third-party dependencies retain their own licenses. Contributions and adoption are not claimed.
