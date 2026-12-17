# Deployment

1. Back up the database, then run `database/GradeX_DB.sql` against `GradeX_DB`. It applies only what is missing. With `sqlcmd`, include `-I`.
2. Run `.\deployment\publish.ps1`. The output folder holds the API and the Angular app on one address, which the sign-in cookie requires.
3. Host it on IIS with the ASP.NET Core 10 Hosting Bundle, **over HTTPS**. Sign-in does not work over plain HTTP except on `localhost`.
4. Set the values in [environment.example](environment.example) as environment variables. The API refuses to start without valid keys.
5. Start it, sign in with the `BootstrapAdmin` account, then remove the `BootstrapAdmin` values.
6. Create a second Super Admin, so one can recover the other's access.

**Back up `Security__EncryptionKey` separately from the database.** If it is lost, every user must set up their authenticator again.

The API trusts forwarded client addresses only from a proxy on the same machine. Behind a proxy on another machine, add it to `ForwardedHeadersOptions.KnownProxies` in `Program.cs`, or rate limits and audit entries will see the proxy's address.
