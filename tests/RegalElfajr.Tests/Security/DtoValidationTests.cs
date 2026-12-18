using System.ComponentModel.DataAnnotations;
using System.Collections;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace RegalElfajr.Tests.Security;

// Guards against unbounded input: every DTO that a controller binds from the request must say how big
// its strings, collections and numbers may be. Reflection over the API assembly, so new DTOs are covered
// without a test edit.
public class DtoValidationTests
{
    private const string FeaturesNamespace = "RegalElfajr.Api.Features";

    // "Type.Property" -> reason. Starts empty: every entry is a deliberate exception that needs a written reason.
    private static readonly Dictionary<string, string> AllowList = new();

    [Fact]
    public void EveryController_HasApiControllerAttribute()
    {
        var controllers = ApiAssembly().GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .ToList();

        Assert.NotEmpty(controllers);

        var missing = controllers
            .Where(t => !Attribute.IsDefined(t, typeof(ApiControllerAttribute), inherit: true))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(missing.Count == 0, "Controllers without [ApiController]: " + string.Join(", ", missing));
    }

    [Fact]
    public void BoundDtos_HaveSizeAndRangeLimits()
    {
        var scanned = new HashSet<Type>();
        var problems = new List<string>();

        foreach (var type in ActionBodyTypes())
        {
            Scan(type, scanned, problems);
        }

        Assert.True(scanned.Count >= 4, $"Expected to scan at least 4 DTO types, scanned {scanned.Count}.");
        Assert.True(problems.Count == 0, "Missing validation attributes:\n" + string.Join("\n", problems));
    }

    private static Assembly ApiAssembly() => typeof(Program).Assembly;

    // Action parameters that come from the request body or are complex types (not services, not primitives).
    private static IEnumerable<Type> ActionBodyTypes()
    {
        var controllers = ApiAssembly().GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));

        foreach (var controller in controllers)
        {
            var actions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => !m.IsSpecialName && m.DeclaringType != typeof(ControllerBase) && m.DeclaringType?.Assembly == ApiAssembly());

            foreach (var action in actions)
            {
                foreach (var parameter in action.GetParameters())
                {
                    if (parameter.GetCustomAttribute<FromServicesAttribute>() is not null) continue;
                    if (parameter.GetCustomAttribute<FromBodyAttribute>() is null && !IsComplexType(parameter.ParameterType)) continue;

                    var type = Unwrap(parameter.ParameterType);
                    if (IsFeatureType(type)) yield return type;
                }
            }
        }
    }

    private static bool IsComplexType(Type type)
    {
        var t = Unwrap(type);
        return t.IsClass && t != typeof(string) && !t.Namespace!.StartsWith("System", StringComparison.Ordinal)
               && !t.Namespace!.StartsWith("Microsoft", StringComparison.Ordinal);
    }

    private static bool IsFeatureType(Type type) =>
        type.Namespace is not null && type.Namespace.StartsWith(FeaturesNamespace, StringComparison.Ordinal);

    private static Type Unwrap(Type type) => Nullable.GetUnderlyingType(type) ?? type;

    private static void Scan(Type type, HashSet<Type> scanned, List<string> problems)
    {
        if (!scanned.Add(type)) return;

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite) continue;
            if (property.SetMethod is null || !property.SetMethod.IsPublic) continue;

            var key = $"{type.Name}.{property.Name}";
            if (AllowList.ContainsKey(key)) continue;

            var propertyType = property.PropertyType;
            var underlying = Unwrap(propertyType);

            if (underlying == typeof(string))
            {
                RequireAny(property, key, problems, typeof(StringLengthAttribute), typeof(MaxLengthAttribute));
            }
            else if (underlying.IsEnum)
            {
                RequireAny(property, key, problems, typeof(EnumDataTypeAttribute));
            }
            else if (IsNumeric(underlying))
            {
                RequireAny(property, key, problems, typeof(RangeAttribute));
            }
            else if (underlying == typeof(bool) || underlying == typeof(DateOnly) || underlying == typeof(Guid))
            {
                // Nothing to bound.
            }
            else if (IsCollection(underlying))
            {
                RequireAny(property, key, problems, typeof(MaxLengthAttribute));
                var element = ElementType(underlying);
                if (element is not null && IsFeatureType(Unwrap(element))) Scan(Unwrap(element), scanned, problems);
            }
            else if (IsFeatureType(underlying))
            {
                Scan(underlying, scanned, problems);
            }
        }
    }

    private static void RequireAny(PropertyInfo property, string key, List<string> problems, params Type[] attributes)
    {
        if (attributes.Any(a => property.GetCustomAttribute(a) is not null)) return;

        problems.Add($"{key} ({property.PropertyType.Name}) needs one of: {string.Join(", ", attributes.Select(a => a.Name))}");
    }

    private static bool IsNumeric(Type t) =>
        t == typeof(byte) || t == typeof(sbyte) || t == typeof(short) || t == typeof(ushort) ||
        t == typeof(int) || t == typeof(uint) || t == typeof(long) || t == typeof(ulong) ||
        t == typeof(float) || t == typeof(double) || t == typeof(decimal);

    private static bool IsCollection(Type t) =>
        t != typeof(string) && t != typeof(byte[]) && typeof(IEnumerable).IsAssignableFrom(t);

    private static Type? ElementType(Type t)
    {
        if (t.IsArray) return t.GetElementType();
        var enumerable = t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            ? t
            : t.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        return enumerable?.GetGenericArguments()[0];
    }
}
