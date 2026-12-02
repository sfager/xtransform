using System;
using System.Collections.Generic;
using System.Reflection;
using System.Xml.XPath;
using XTransform.Xdm;

namespace XTransform.Compat;

/// <summary>
/// One extension function made from the public instance methods of an extension object that share a name and a parameter count.
/// Overloads are told apart by the XPath type of each argument at the call.
/// </summary>
internal sealed class ObjectMethodFunction : IExtensionFunction
{
    private readonly object _target;
    private readonly IReadOnlyList<MethodInfo> _overloads;

    public ObjectMethodFunction(string namespaceUri, string name, object target, IReadOnlyList<MethodInfo> overloads, int arity)
    {
        Name = new QName(namespaceUri, name);
        _target = target;
        _overloads = overloads;
        SequenceType[] types = new SequenceType[arity];
        for (int i = 0; i < arity; i++)
        {
            types[i] = SequenceType.AnySequence;
        }

        ArgumentTypes = types;
    }

    public QName Name { get; }

    public IReadOnlyList<SequenceType> ArgumentTypes { get; }

    public SequenceType ResultType => SequenceType.AnySequence;

    public XdmSequence Invoke(IReadOnlyList<XdmSequence> arguments)
    {
        MethodInfo method = Choose(arguments);
        ParameterInfo[] parameters = method.GetParameters();
        object?[] values = new object?[parameters.Length];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = ClrValues.FromXdm(arguments[i], parameters[i].ParameterType);
        }

        object? result;
        try
        {
            result = method.Invoke(_target, values);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new InvalidOperationException($"The extension function '{Name.LocalName}' failed: {ex.InnerException.Message}", ex.InnerException);
        }

        return ClrValues.ToXdm(result);
    }

    // The overload whose parameter types suit the XPath types of the arguments best; the first declared wins a tie.
    private MethodInfo Choose(IReadOnlyList<XdmSequence> arguments)
    {
        if (_overloads.Count == 1)
        {
            return _overloads[0];
        }

        MethodInfo best = _overloads[0];
        int bestScore = -1;
        foreach (MethodInfo candidate in _overloads)
        {
            ParameterInfo[] parameters = candidate.GetParameters();
            int score = 0;
            for (int i = 0; i < parameters.Length; i++)
            {
                score += Score(parameters[i].ParameterType, ClrValues.KindOf(arguments[i]));
            }

            if (score > bestScore)
            {
                best = candidate;
                bestScore = score;
            }
        }

        return best;
    }

    private static int Score(Type parameter, ClrValues.Kind kind)
    {
        if (parameter == typeof(object))
        {
            return 1;
        }

        bool matches = kind switch
        {
            ClrValues.Kind.Boolean => parameter == typeof(bool),
            ClrValues.Kind.Number => parameter == typeof(double) || parameter == typeof(int) || parameter == typeof(long)
                || parameter == typeof(float) || parameter == typeof(decimal) || parameter == typeof(short),
            ClrValues.Kind.String => parameter == typeof(string),
            _ => parameter == typeof(XPathNodeIterator) || parameter == typeof(XPathNavigator) || parameter == typeof(XPathNavigator[]),
        };
        return matches ? 2 : 0;
    }

    /// <summary>The functions an extension object offers in a namespace: its public instance methods, but none inherited from <see cref="object"/>.</summary>
    public static IEnumerable<ObjectMethodFunction> For(string namespaceUri, object target)
    {
        Dictionary<string, List<MethodInfo>> groups = new Dictionary<string, List<MethodInfo>>(StringComparer.Ordinal);
        foreach (MethodInfo method in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.DeclaringType == typeof(object) || method.IsSpecialName || method.IsGenericMethodDefinition)
            {
                continue;
            }

            string key = method.Name + "#" + method.GetParameters().Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!groups.TryGetValue(key, out List<MethodInfo>? list))
            {
                list = new List<MethodInfo>();
                groups.Add(key, list);
            }

            list.Add(method);
        }

        foreach (List<MethodInfo> overloads in groups.Values)
        {
            yield return new ObjectMethodFunction(namespaceUri, overloads[0].Name, target, overloads, overloads[0].GetParameters().Length);
        }
    }
}
