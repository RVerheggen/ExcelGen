# Column choices

Available from version 1.3. Attributes describe the columns of every export. To change the columns of a single export, for example because not every user may see all data, pass your choices to `ToExcel`:

```csharp
people.ToExcel(columns =>
{
    columns.Name.Header = "Naam";
    columns.Phone.IsHidden = true;
    if (!user.IsManager)
        columns.Salary.Remove();
}).SaveAs("people.xlsx");
```

`columns` has a property for each `[ExcelColumn]` of the class, so your editor completes the names and the compiler finds typing mistakes. It works the same for rows that come from a database as an `IAsyncEnumerable`.

Member | What it does
-------|-------------
Header | Changes the text in the header row. It starts with the name from the attribute
IsHidden | Hides or shows the column. It starts with the value from the attribute
Remove() | Leaves the column out of the file. The columns after it move up

**Hidden is not the same as removed.** The values of a hidden column are in the file, and everyone who opens it can show the column again. Use `Remove()` for data that the reader may not see.

## Several sheets

Each sheet has its own choices:

```csharp
workbook.AddSheet("Everyone", people, columns => columns.Salary.Remove());
workbook.AddSheet("Managers", people);
```

## Reusing choices

Put them in a method and pass that. The class for `Person` is called `Person_ExcelColumns`:

```csharp
private static void WithoutPrivateData(Person_ExcelColumns columns)
{
    columns.Phone.Remove();
    columns.Salary.Remove();
}
```

```csharp
people.ToExcel(WithoutPrivateData).SaveAs("people.xlsx");
```

## Good to know

- A removed column loses its total. Without any totals left, there is no totals row. The label goes to the first visible column, unless that has a total itself.
- [Formulas](Formulas.md) follow the columns that are left. When a column that they need is removed, only their value remains, which can still reveal something about it.
- Conditional styles keep working when their condition uses a removed column.
- These mistakes throw an exception in `ToExcel` or `AddSheet`, before anything is saved: two columns with the same header (ignoring case), an empty header, and removing all columns.
- Columns can only be changed inside the call. Changing one later throws an exception too.
- `Header` only changes the header row. The label of the totals row and the texts of enums and booleans come from the attributes.
- The order of the columns is always that of the class.
