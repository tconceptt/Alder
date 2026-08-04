using Alder.Binding.BoundNodes;
using Alder.Binding.Services;
using Alder.Diagnostics;
using Alder.Parsing;
using Alder.Runtime.Semantics;

namespace Alder.Binding.Binders;

[BindsNode(typeof(CompoundAssignExpr))]
internal static class CompoundAssignBinder
{
    public static BoundExpr Bind(CompoundAssignExpr expr, BindingContext context, BinderContext binder)
    {
        AssignBinder.EnsureVariableIsAssignable(expr.Name.Lexeme, context);
        var value = binder.Bind(expr.Value, context);
        var target = NamedTargetBindingService.Resolve(expr.Name.Lexeme, context, value.StaticType);
        var isValueConstant = BoundExpr.IsConstantExpression(value);
        ValidateCompoundConversion(expr, target.StaticType, value, isValueConstant);
        return new BoundCompoundAssignExpr(expr.Name.Lexeme, expr.Op.Type, value, target.StaticType, target.LocalId, isValueConstant);
    }

    // §12.21.4: reject compound assignments whose right side cannot legally convert to the target.
    // Only statically known scalar numeric pairs are judged here; everything else defers to runtime
    // validation, which applies the same rule with the constant flag recorded on the bound node.
    private static void ValidateCompoundConversion(
        CompoundAssignExpr expr, BoundType targetType, BoundExpr value, bool isValueConstant)
    {
        if (targetType is BoundUnknownType || value.StaticType is BoundUnknownType)
            return;

        var targetClr = targetType.ClrType;
        var rhsClr = value.StaticType.ClrType;
        if (targetClr == typeof(object) || rhsClr == typeof(object))
            return;

        var legality = CompoundAssignmentLegality.Classify(expr.Op.Type, targetClr, rhsClr, value, isValueConstant);

        if (legality is CompoundAssignmentLegality.Result.IllegalShiftCount)
        {
            throw new AlderException(
                DiagnosticDescriptors.BadBinaryOps,
                TokenLexemes.GetCanonical(expr.Op.Type),
                targetClr.Name,
                rhsClr.Name);
        }

        if (legality is not CompoundAssignmentLegality.Result.Illegal)
            return;

        if (isValueConstant && CompoundAssignmentLegality.TryGetConstantIntegralValue(value, out var constant))
            throw new AlderException(DiagnosticDescriptors.ConstantValueCannotConvert, constant, targetClr.Name);

        throw new AlderException(DiagnosticDescriptors.ExplicitConversionExists, rhsClr.Name, targetClr.Name);
    }
}
