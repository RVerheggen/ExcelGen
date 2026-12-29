# Diagnostics

ExcelGen reports configuration problems during source generation.

## Active diagnostics

ID | Severity | Meaning
---|----------|--------
<a id="excelgen001"></a>EXCELGEN001 | Warning | An `[ExcelClass]` type has no public, readable instance properties annotated with `[ExcelColumn]`
<a id="excelgen002"></a>EXCELGEN002 | Error | A color setting, such as `HeaderBackgroundColor` or `TextColor`, is not a valid `#RRGGBB` value
<a id="excelgen003"></a>EXCELGEN003 | Warning | An annotated property type is not supported
<a id="excelgen004"></a>EXCELGEN004 | Error | Two annotated properties resolve to the same column name, ignoring case
<a id="excelgen005"></a>EXCELGEN005 | Error | Two annotated properties use the same explicit order
<a id="excelgen006"></a>EXCELGEN006 | Error | An explicitly assigned column order is not between 1 and 16,384, the number of columns in Excel
<a id="excelgen007"></a>EXCELGEN007 | Error | A non-empty format is applied to a supported nullable type that cannot use Excel number formatting
<a id="excelgen008"></a>EXCELGEN008 | Warning | Explicit ordering leaves gaps that implicit columns cannot fill
<a id="excelgen009"></a>EXCELGEN009 | Error | An explicitly assigned column width is zero or negative
<a id="excelgen010"></a>EXCELGEN010 | Error | An explicitly assigned worksheet font size is not above 0 and at most 409, the largest that Excel supports
<a id="excelgen011"></a>EXCELGEN011 | Error | An explicitly assigned column name is empty or whitespace
<a id="excelgen012"></a>EXCELGEN012 | Warning | An explicitly assigned number format, such as `Format` or `DateFormat`, is empty or whitespace
<a id="excelgen013"></a>EXCELGEN013 | Error | `[ExcelColumn]` is applied to a static property, indexer, non-public property, or property without a public getter
<a id="excelgen014"></a>EXCELGEN014 | Error | `[ExcelClass]` is applied to a static, generic, nested, or non-public type
<a id="excelgen015"></a>EXCELGEN015 | Error | Multiple annotated types have the same simple name, ignoring case, and would produce colliding generated names
<a id="excelgen016"></a>EXCELGEN016 | Error | An alignment or `BooleanStyle` property has an unsupported enum value
<a id="excelgen017"></a>EXCELGEN017 | Error | A number format has an unclosed quote or bracket, or ends with `\`, `_` or `*`, so Excel cannot open the file
<a id="excelgen018"></a>EXCELGEN018 | Error | `BooleanStyle`, `TrueText` or `FalseText` is used on a property that is not a `bool`, only one of the texts is set, or the texts are combined with another `BooleanStyle`
<a id="excelgen019"></a>EXCELGEN019 | Error | `[ExcelStyleWhen]` names a property that does not exist or is not a public `bool`, sets no style, or is used on a property without `[ExcelColumn]`
<a id="excelgen020"></a>EXCELGEN020 | Error | `Total` does not work for the type of the property, such as the sum of a text
<a id="excelgen021"></a>EXCELGEN021 | Error | `IsLink` is set on a property that is not a `Uri`
<a id="excelgen022"></a>EXCELGEN022 | Warning | `DateFormat` contains hours or seconds, which show as `00:00` because it is only used for dates without a time. Use `DateTimeFormat` for dates with a time
<a id="excelgen023"></a>EXCELGEN023 | Error | Excel cannot read or calculate the [`Formula`](Formulas.md) of a column, or the column cannot have one. The message tells what is wrong
<a id="excelgen024"></a>EXCELGEN024 | Error | The [`Path`](NestedProperties.md) of a column does not lead to a public property, or two columns have the same name

Nullable numeric, date and time types support number formats. Unsupported nullable property types receive `EXCELGEN003` instead of an additional `EXCELGEN007`.

## Quick fixes

From version 1.3, editors can solve many of these problems for you. Click the underlined name, press `Ctrl+.` in Visual Studio or Visual Studio Code, or `Alt+Enter` in Rider, and choose the fix:

Problem | Fix
--------|----
A class without columns (`EXCELGEN001`) | Adds `[ExcelColumn]` to all public properties of a supported type, so you only have to type `[ExcelClass]`
A wrong color (`EXCELGEN002`) | Changes `DDEBF7`, `#FFF` or `Red` to `#DDEBF7`, `#FFFFFF` or `#FF0000`
Duplicate, impossible or missing orders (`EXCELGEN005`, `006`, `008`) | Renumbers the columns and keeps their sequence
A property or class that is not public (`EXCELGEN013`, `014`) | Makes it public, if everything it uses is public too
A time in `DateFormat` (`EXCELGEN022`) | Uses `DateTimeFormat` instead, if that is not set yet
A mistake in a formula (`EXCELGEN023`) | Corrects a misspelled property name, and `;` between arguments
A misspelled path (`EXCELGEN024`, from version 1.4) | Corrects the names
A setting that cannot work (`EXCELGEN007`, `009` to `012`, `020`, `021`) | Removes the setting

There is no fix when the right solution is not clear, such as for two columns with the same name. Visual Studio needs version 17.7 or later for these fixes. They only change your code when you choose one, and are not part of your application.

## When code is not generated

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
