using System;
using System.Collections.Generic;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;
using ExcelGen.Samples;

// for WorkbookFactory + ExcelGenRuntime.SaveAs extension

var people = new List<Person>
{
    new Person { Name = "Alice", BirthDate = new DateTime(1985,1,2), Salary = 50000m },
    new Person { Name = "Bob", BirthDate = new DateTime(1990,6,7), Salary = 60000m }
};

// people.ToExcel().SaveAs("people2.xlsx");

var wb = WorkbookFactory.Create();           // returns ExcelWorkbook (public wrapper)
// This method will be generated into this project by the generator:
wb.AddSheet("People", people);

// Save via runtime helper (extension method SaveAs exists)
wb.SaveAs("people.xlsx");
Console.WriteLine("Saved people.xlsx");
