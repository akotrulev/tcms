using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace Tcms.ContractTests;

/// <summary>
/// The methods a compiled method calls, with their generic arguments closed. Read from IL because that is where the static
/// type of a response body survives: a handler answers <c>Task&lt;IResult&gt;</c>, and only the call to
/// <c>Results.Ok&lt;T&gt;</c> says what <c>T</c> is.
/// </summary>
internal static class CompiledCalls
{
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    /// <summary>Every method and constructor <paramref name="method"/> names, lambdas included (they are <c>ldftn</c> operands).</summary>
    public static IEnumerable<MethodBase> Of(MethodBase method) => OperandsOf(method).OfType<MethodBase>();

    /// <summary>The methods and string literals <paramref name="method"/> names, in the order its code names them.</summary>
    public static IEnumerable<object> OperandsOf(MethodBase method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = BodyOf(method);
        var il = body.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        var typeArguments = body.DeclaringType is { IsGenericType: true } type ? type.GetGenericArguments() : null;
        var methodArguments = body.IsGenericMethod ? body.GetGenericArguments() : null;
        var position = 0;
        while (position < il.Length)
        {
            short value = il[position++];
            if (value == 0xFE)
            {
                value = unchecked((short)(0xFE00 | il[position++]));
            }

            var code = OpCodesByValue[value];
            if (code.OperandType == OperandType.InlineMethod)
            {
                yield return body.Module.ResolveMethod(BitConverter.ToInt32(il, position), typeArguments, methodArguments)!;
            }
            else if (code.OperandType == OperandType.InlineString)
            {
                yield return body.Module.ResolveString(BitConverter.ToInt32(il, position));
            }

            position += OperandLength(code.OperandType, il, position);
        }
    }

    /// <summary>The code an <c>async</c> or iterator method runs is its state machine's <c>MoveNext</c>, closed over the same arguments.</summary>
    public static MethodBase BodyOf(MethodBase method)
    {
        var machine = method.GetCustomAttribute<StateMachineAttribute>()?.StateMachineType;
        if (machine is null)
        {
            return method;
        }

        if (machine.IsGenericTypeDefinition)
        {
            var declaring = method.DeclaringType is { IsGenericType: true } type ? type.GetGenericArguments() : [];
            var own = method.IsGenericMethod ? method.GetGenericArguments() : [];
            machine = machine.MakeGenericType([.. declaring, .. own]);
        }

        return machine.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.NonPublic)!;
    }

    private static int OperandLength(OperandType operand, byte[] il, int position) => operand switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
        _ => 4,
    };
}
