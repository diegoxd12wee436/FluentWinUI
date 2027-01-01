// Compile with the project's .NET SDK and run against the built Core assembly.
// Usage: dotnet GenerateCompactApiManifest.dll FluentWinUI.Core.dll compact-api.json
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

internal static class GenerateCompactApiManifest
{
    static string Name(Type type)
    {
        if (type.IsByRef) return Name(type.GetElementType()!) + "&";
        if (type.IsArray) return Name(type.GetElementType()!) + "[]";
        if (type.IsGenericType)
        {
            var args=type.GetGenericArguments();
            if(type.GetGenericTypeDefinition()==typeof(Nullable<>)) return Name(args[0])+"?";
            return type.Name.Split('`')[0]+"<"+string.Join(", ",args.Select(Name))+">";
        }
        return type == typeof(string) ? "string" : type == typeof(double) ? "double" :
            type == typeof(int) ? "int" : type == typeof(bool) ? "bool" :
            type == typeof(float) ? "float" : type == typeof(void) ? "void" : type.Name;
    }

    static object[] Methods(Type type, BindingFlags flags) => type.GetMethods(flags | BindingFlags.Public | BindingFlags.DeclaredOnly)
        .Where(m=>!m.IsSpecialName)
        .OrderBy(m=>m.Name,StringComparer.Ordinal)
        .ThenBy(m=>m.GetParameters().Length)
        .ThenBy(m=>m.ToString(),StringComparer.Ordinal)
        .Select(m=>(object)new {
            name=m.Name, returns=Name(m.ReturnType), generic=m.IsGenericMethodDefinition ?
                m.GetGenericArguments().Select(t=>t.Name).ToArray() : Array.Empty<string>(),
            parameters=m.GetParameters().Select(p=>new {
                name=p.Name, type=Name(p.ParameterType),
                optional=p.IsOptional, defaultValue=p.HasDefaultValue ?
                    p.DefaultValue is null ? "null" : Convert.ToString(p.DefaultValue,CultureInfo.InvariantCulture) : null,
                @params=p.CustomAttributes.Any(a=>a.AttributeType.Name is "ParamArrayAttribute" or "ParamCollectionAttribute")
            }).ToArray()
        }).ToArray();

    static int Main(string[] args)
    {
        if(args.Length!=2)return 1;
        var asm=Assembly.LoadFrom(Path.GetFullPath(args[0]));
        Type Type(string name)=>asm.GetType("FluentWinUI.Core."+name,true)!;
        var data=new {
            schema=1, assembly=asm.GetName().Name, version=asm.GetName().Version?.ToString(),
            canonicalImport="using static FluentWinUI.Core.Fluent;",
            extensionNamespace="FluentWinUI.Core",
            factories=Methods(Type("Fluent"),BindingFlags.Static),
            compactModifiers=Methods(Type("FluentCompactExtensions"),BindingFlags.Static),
            chartModifiers=Methods(Type("ChartExtensions"),BindingFlags.Static),
            elementModifiers=Methods(Type("FluentElement"),BindingFlags.Instance),
            aliases=new[]{
                new {prefer="Bg",legacy="Background"},new{prefer="Color",legacy="TextColor"},
                new{prefer="BorderRadius",legacy="Round"},new{prefer="Pad",legacy="Padding"}
            },
            hosting=new{source="FluentWinUI/Hosting/FluentHostingExtensions.cs",requiredImport="using FluentWinUI.Hosting;",
                applyTargets=new[]{"Window","Page","UserControl","Grid","FluentHost"},returns="AppliedElement",
                contract="Apply appends to empty or existing Fluent destination; SetFluentContent explicitly replaces native content; Mount replaces Fluent roots"},
            semantics=new[]{
                "Fluent.Text intrinsic height unless explicitly fixed; UI.Text legacy",
                "Fluent.Card semantic raster+GPU; FluentElement.Card legacy GPU card",
                "HStack/VStack gap required overload; no implicit Spacer",
                "Place named physical edges in Overlay; opposite edges conflict with fixed size",
                "Chart takes immutable data; Percent uses percentage points 0..100",
                "No 13B per-data tooltip, distinct series, dynamic chart buffer; generic SizeMode deferred"
            }
        };
        File.WriteAllText(args[1],JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true})+"\n");
        return 0;
    }
}
