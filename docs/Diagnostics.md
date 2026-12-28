# Diagnostics

ExcelGen reports configuration problems during source generation.

## Active diagnostics

ID | Severity | Meaning
---|----------|--------
EXCELGEN001 | Warning | An `[ExcelClass]` type has no public, readable instance properties annotated with `[ExcelColumn]`
EXCELGEN002 | Error | A color setting, such as `HeaderBackgroundColor` or `TextColor`, is not a valid `#RRGGBB` value
EXCELGEN003 | Warning | An annotated property type is not supported
EXCELGEN004 | Error | Two annotated properties resolve to the same column name, ignoring case
EXCELGEN005 | Error | Two annotated properties use the same explicit order
EXCELGEN006 | Error | An explicitly assigned column order is not between 1 and 16,384, the number of columns in Excel
EXCELGEN007 | Error | A non-empty format is applied to a supported nullable type that cannot use Excel number formatting
EXCELGEN008 | Warning | Explicit ordering leaves gaps that implicit columns cannot fill
EXCELGEN009 | Error | An explicitly assigned column width is zero or negative
EXCELGEN010 | Error | An explicitly assigned worksheet font size is not above 0 and at most 409, the largest that Excel supports
EXCELGEN011 | Error | An explicitly assigned column name is empty or whitespace
EXCELGEN012 | Warning | An explicitly assigned number format, such as `Format` or `DateFormat`, is empty or whitespace
EXCELGEN013 | Error | `[ExcelColumn]` is applied to a static property, indexer, non-public property, or property without a public getter
EXCELGEN014 | Error | `[ExcelClass]` is applied to a static, generic, nested, or non-public type
EXCELGEN015 | Error | Multiple annotated types have the same simple name, ignoring case, and would produce colliding generated names
EXCELGEN016 | Error | An alignment or `BooleanStyle` property has an unsupported enum value
EXCELGEN017 | Error | A number format has an unclosed quote or bracket, or ends with `\`, `_` or `*`, so Excel cannot open the file
EXCELGEN018 | Error | `BooleanStyle`, `TrueText` or `FalseText` is used on a property that is not a `bool`, only one of the texts is set, or the texts are combined with another `BooleanStyle`
EXCELGEN019 | Error | `[ExcelStyleWhen]` names a property that does not exist or is not a public `bool`, sets no style, or is used on a property without `[ExcelColumn]`
EXCELGEN020 | Error | `Total` does not work for the type of the property, such as the sum of a text
EXCELGEN021 | Error | `IsLink` is set on a property that is not a `Uri`
EXCELGEN022 | Warning | `DateFormat` contains hours or seconds, which show as `00:00` because it is only used for dates without a time. Use `DateTimeFormat` for dates with a time

Nullable numeric, date and time types support number formats. Unsupported nullable property types receive `EXCELGEN003` instead of an additional `EXCELGEN007`.

When a type has an Error diagnostic, ExcelGen does not emit its mapper or dispatcher case. Types with Warning diagnostics continue generating. If every discovered type is invalid, no dispatcher is emitted.

## Turning off a warning

Some warnings are about something you may want, such as `EXCELGEN022` when dates should show `00:00`. Turn such a warning off in one place:

```csharp
#pragma warning disable EXCELGEN022
[assembly: ExcelDefaults(DateFormat = "dd-MM-yyyy HH:mm")]
#pragma warning restore EXCELGEN022
```

Or for the whole project, in the `.csproj`:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);EXCELGEN022</NoWarn>
</PropertyGroup>
```

`dotnet_diagnostic.EXCELGEN022.severity = none` in an `.editorconfig` works too. If your project treats warnings as errors, use `WarningsNotAsErrors` instead of `NoWarn` to keep seeing the warning without stopping the build.
