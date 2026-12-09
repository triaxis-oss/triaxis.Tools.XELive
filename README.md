# triaxis.Tools.XELive

Live monitoring of commands executed on Microsoft SQL Server, using Extended Events.
XELive creates a temporary event session, streams completed batches and RPC calls to the console,
and drops the session again when you stop it.

## Installation

```
dotnet tool install -g triaxis.Tools.XELive
```

The login needs `ALTER ANY EVENT SESSION` and `VIEW SERVER STATE`.

## Usage

```
XELive [options]
```

Press `Q`, `Esc` or `Ctrl+C` to stop; the event session is torn down before XELive exits.

Each event prints as one line with its time, event name, duration, database and statement.
Parameters of `sp_executesql` calls are substituted into the statement, and the columns a `SELECT`
reads from a table are collapsed to `*` when there are more than three. Events that wrote to the
database are highlighted.

| Option | Description |
|---|---|
| `-p`, `--profile <name>` | Profile to use (see Profiles below) |
| `--connection-string <cs>` | Connection string override |
| `-q`, `--query <expr>` | Filter applied by the server to each event, e.g. `"client_app_name LIKE 'MyApp%'"` |
| `--procedure-statements` | Include individual stored procedure statements |
| `-t`, `--show-transaction-ids` | Show transaction IDs |
| `-C`, `--no-collapse` | Show `SELECT` column lists in full |
| `-D`, `--only-database <db>` | Show only events in databases matching this name or `LIKE` pattern, e.g. `MyDb%` |
| `--only-user <user>` | Show only events of this Windows user |
| `--only-statement <stmt>` | Show only this exact statement |
| `--only-prefix <prefix>` | Show only statements starting with this prefix |
| `--ignore-database <db>` | Hide events in databases matching this name or `LIKE` pattern |
| `--ignore-user <user>` | Hide events of this Windows user |
| `--ignore-statement <stmt>` | Hide this exact statement |
| `--ignore-prefix <prefix>` | Hide statements starting with this prefix |

Repeat a filter option to give it several values, e.g. `--only-database A --only-database B`.
Filters are case-insensitive and add to those of the profile.

## Profiles

Profiles are read from `appsettings.json` next to the tool, then from `~/.xelive.json`.
XELive uses the profile named by `--profile`, otherwise the one marked `isDefault`, otherwise the
one named `default`. The built-in `default` profile connects to the local default instance with
integrated security.

```json
{
    "profiles": [
        {
            "name": "dev",
            "isDefault": true,
            "inheritFrom": "default",
            "connectionString": "Server=localhost;User Id=sa;Password=...;TrustServerCertificate=true",
            "ignoreDatabases": [ "msdb" ],
            "ignorePrefixes": [ "SET " ]
        }
    ]
}
```

A profile takes the connection string and flags (`individualStatements`, `showTransactionIds`,
`noCollapse`) of the one it inherits from unless it sets its own, and adds its filter lists
(`onlyDatabases`, `onlyUsers`, `onlyStatements`, `onlyPrefixes`, `ignoreDatabases`, `ignoreUsers`,
`ignoreStatements`, `ignorePrefixes`) to the inherited ones.

## License

This package is licensed under the [MIT License](https://github.com/triaxis-oss/triaxis.Tools.XELive/blob/master/LICENSE.txt)

Copyright &copy; 2019 triaxis s.r.o.
