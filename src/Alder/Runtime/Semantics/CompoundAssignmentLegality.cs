using Alder.Binding;
using Alder.Binding.Binders;
using Alder.Binding.BoundNodes;
using Alder.Parsing;

namespace Alder.Runtime.Semantics;

/// <summary>
/// ECMA-334 §12.21.4 compound-assignment legality for statically known scalar numeric operands.
/// The binder rejects illegal shapes up front, the compiled emitter uses this to decide whether its
/// typed fast path may elide the runtime conversion check, and the interpreter range-checks deferred
/// constants — one rule for all three consumers. Anything not decidable from static types alone
/// (object/dynamic operands, enums, bool, string, char, nullable, user-defined operators) returns
/// <see cref="Result.Unresolved"/> and keeps the existing runtime behavior.
/// </summary>
internal static class CompoundAssignmentLegality
{
    internal enum Result
    {
        /// Not statically decidable; runtime validation decides with the actual operand types.
        Unresolved,
        /// Legal under §12.21.4 with no further checks.
        Legal,
        /// Legal only if the constant right-hand value fits the target at runtime (§10.2.11).
        LegalWithConstantRangeCheck,
        /// Never legal; the binder reports CS0266, or CS0031 for an out-of-range constant.
        Illegal,
        /// Never legal; no predefined shift operator applies to the count type (CS0019).
        IllegalShiftCount,
    }

    internal static Result Classify(
        TokenType compoundOperator,
        Type targetType,
        Type rhsType,
        BoundExpr? rhs,
        bool rhsIsConstantExpression)
    {
        if (!OperatorRegistry.CompoundToBaseOperator.TryGetValue(compoundOperator, out var baseOp))
            return Result.Unresolved;

        // §12.11: predefined shift operators take an int count, so the right side must implicitly
        // convert to int. Wider integrals (uint/long/ulong) have no applicable operator (CS0019).
        if (baseOp is TokenType.LessLess or TokenType.GreaterGreater or TokenType.GreaterGreaterGreater)
            return BinaryBinder.IsShiftCountType(rhsType) ? Result.Legal : Result.IllegalShiftCount;

        // StarStar is Alder's power operator with no C# compound counterpart; leave it to the runtime.
        if (baseOp is TokenType.StarStar)
            return Result.Unresolved;

        if (!IsDecidableNumeric(targetType) || !IsDecidableNumeric(rhsType))
            return Result.Unresolved;

        var resultType = BinaryBinder.InferArithmeticResultType(targetType, rhsType, baseOp);
        if (resultType == typeof(object))
            return Result.Unresolved;

        // First bullet: the operator result is implicitly convertible to the target (x = x op y).
        if (TypeHelpers.CanImplicitlyConvert(resultType, targetType))
            return Result.Legal;

        // Second bullet: the result is explicitly convertible (always true for numeric pairs) and the
        // right side is implicitly convertible to the target, so x = (T)(x op y) applies.
        if (TypeHelpers.CanImplicitlyConvert(rhsType, targetType))
            return Result.Legal;

        // §10.2.11: a constant int/long expression is implicitly convertible to a narrower integral
        // target it fits. Non-literal constants (1 + 2) are range-checked at runtime.
        if (rhsIsConstantExpression && IsConstantConversionTarget(rhsType, targetType))
        {
            return TryGetConstantIntegralValue(rhs, out var value)
                ? ConstantFitsTarget(value, targetType) ? Result.Legal : Result.Illegal
                : Result.LegalWithConstantRangeCheck;
        }

        return Result.Illegal;
    }

    // Only plain numerics are decidable statically; char follows the legacy runtime path because
    // Alder historically accepts in-range constant chars, and enums/bool/string dispatch elsewhere.
    private static bool IsDecidableNumeric(Type type) =>
        TypeHelpers.IsArithmetic(type) && type != typeof(char) && !type.IsEnum
        && Nullable.GetUnderlyingType(type) == null;

    // §10.2.11: int constants convert to sbyte/byte/short/ushort/uint/ulong, long constants to ulong.
    private static bool IsConstantConversionTarget(Type sourceType, Type targetType) =>
        sourceType == typeof(int)
            ? targetType == typeof(sbyte) || targetType == typeof(byte)
              || targetType == typeof(short) || targetType == typeof(ushort)
              || targetType == typeof(uint) || targetType == typeof(ulong)
            : sourceType == typeof(long) && targetType == typeof(ulong);

    private static bool ConstantFitsTarget(long value, Type targetType) =>
        targetType == typeof(sbyte) ? value is >= sbyte.MinValue and <= sbyte.MaxValue
            : targetType == typeof(byte) ? value is >= byte.MinValue and <= byte.MaxValue
            : targetType == typeof(short) ? value is >= short.MinValue and <= short.MaxValue
            : targetType == typeof(ushort) ? value is >= ushort.MinValue and <= ushort.MaxValue
            : value >= 0;

    internal static bool TryGetConstantIntegralValue(BoundExpr? expr, out long value)
    {
        value = 0;
        switch (expr)
        {
            case BoundLiteralExpr { Value: int i }:
                value = i;
                return true;
            case BoundLiteralExpr { Value: long l }:
                value = l;
                return true;
            case BoundUnaryExpr { Operator: TokenType.Minus, Operand: BoundLiteralExpr { Value: int mi } }:
                value = -(long)mi;
                return true;
            case BoundUnaryExpr { Operator: TokenType.Minus, Operand: BoundLiteralExpr { Value: long ml } }:
                value = -ml;
                return true;
            case BoundUnaryExpr { Operator: TokenType.Plus, Operand: BoundLiteralExpr { Value: int pi } }:
                value = pi;
                return true;
            default:
                return false;
        }
    }
}
