using System.Runtime.CompilerServices;
using VerifyTests;

namespace ExcelGen.Generator.Tests;

public static class VerifyInit
{
    [ModuleInitializer]
    public static void Init()
    {
        VerifySourceGenerators.Initialize();
    }
}