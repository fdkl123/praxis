using System;
using System.Collections.Generic;
using System.Reflection;
using Praxis.Binding;
using Praxis.Errors;
using Praxis.Evaluation;
using Praxis.Contexts;
using Praxis.Text;

namespace Praxis.Invocation
{
    /// <summary>
    /// Assignable location protocol: Get()/Set() over variables, members, and indexers.
    /// The critical piece is the struct write-back chain: for `transform.position.x = 5`,
    /// setting x mutates a boxed Vector3 copy, and <see cref="Set"/> propagates the box
    /// back up through the position property setter — without this, struct member
    /// assignment is a silent no-op (a naive interpreter behavior).
    /// </summary>
    public abstract class LValue
    {
        public abstract Type TargetType { get; }
        public abstract EvalValue Get();
        public abstract void Set(EvalValue value, TextSpan span);

        protected static object CoerceForAssignment(EvalValue value, Type target, TextSpan span)
        {
            if (ConversionEngine.TryImplicit(value, target, out var converted))
                return converted;
            throw new PraxisBindException(ErrorCodes.NoConversion,
                $"cannot implicitly convert {(value.IsNull ? "null" : OverloadResolver.FriendlyName(value.EffectiveType))} to {OverloadResolver.FriendlyName(target)}",
                span);
        }
    }

    public sealed class VariableLValue : LValue
    {
        private readonly VariableScope _scope;
        private readonly string _name;
        private readonly Type _staticType;

        public VariableLValue(VariableScope scope, string name, Type staticType)
        {
            _scope = scope;
            _name = name;
            _staticType = staticType;
        }

        public override Type TargetType => _staticType ?? typeof(object);

        public override EvalValue Get()
        {
            _scope.TryGet(_name, out var value, out var type);
            return value == null ? EvalValue.Null(type) : EvalValue.Of(value, type);
        }

        public override void Set(EvalValue value, TextSpan span)
        {
            if (!_scope.TryAssign(_name, value.Value))
                _scope.Declare(_name, value.Value, value.EffectiveType);
        }
    }

    /// <summary>Field or property, with optional owner write-back for value-type owners.</summary>
    public sealed class MemberLValue : LValue
    {
        private readonly MemberInfo _member;
        private object _instance;
        /// <summary>Owner lvalue when the instance is a value type read from another location.</summary>
        private readonly LValue _ownerWriteBack;

        public MemberLValue(MemberInfo member, object instance, LValue ownerWriteBack)
        {
            _member = member;
            _instance = instance;
            _ownerWriteBack = ownerWriteBack;
        }

        public override Type TargetType =>
            _member is PropertyInfo property ? property.PropertyType : ((FieldInfo)_member).FieldType;

        public override EvalValue Get()
        {
            object value;
            if (_member is PropertyInfo property)
                value = property.GetValue(property.GetMethod?.IsStatic == true ? null : _instance);
            else
                value = ((FieldInfo)_member).GetValue(((FieldInfo)_member).IsStatic ? null : _instance);
            return value == null ? EvalValue.Null(TargetType) : EvalValue.Of(value, TargetType);
        }

        public override void Set(EvalValue value, TextSpan span)
        {
            var converted = CoerceForAssignment(value, TargetType, span);

            if (_member is PropertyInfo property)
            {
                if (property.SetMethod == null)
                    throw new PraxisBindException(ErrorCodes.ReadOnlyTarget,
                        $"property '{property.Name}' is read-only (no setter)", span);
                property.SetValue(property.SetMethod.IsStatic ? null : _instance, converted);
            }
            else
            {
                var field = (FieldInfo)_member;
                if (field.IsInitOnly || field.IsLiteral)
                    throw new PraxisBindException(ErrorCodes.ReadOnlyTarget,
                        $"field '{field.Name}' is read-only", span);
                field.SetValue(field.IsStatic ? null : _instance, converted);
            }

            // struct write-back: _instance is a boxed copy of a value-type owner —
            // push the mutated box back into the location it was read from
            if (_ownerWriteBack != null && _instance != null && _instance.GetType().IsValueType)
                _ownerWriteBack.Set(EvalValue.Of(_instance), span);
        }
    }

    /// <summary>Array element or indexer property (fixes a naive interpreter's silent `dict[k]=v` no-op).</summary>
    public sealed class IndexerLValue : LValue
    {
        private readonly object _target;
        private readonly IReadOnlyList<EvalValue> _indices;
        private readonly PropertyInfo _indexer;     // null for arrays
        private readonly object[] _coercedIndices;  // resolved for the indexer overload

        private IndexerLValue(object target, IReadOnlyList<EvalValue> indices,
            PropertyInfo indexer, object[] coercedIndices)
        {
            _target = target;
            _indices = indices;
            _indexer = indexer;
            _coercedIndices = coercedIndices;
        }

        public static IndexerLValue ForArray(Array array, IReadOnlyList<EvalValue> indices) =>
            new IndexerLValue(array, indices, null, null);

        public static IndexerLValue ForIndexer(object target, PropertyInfo indexer, object[] coercedIndices) =>
            new IndexerLValue(target, null, indexer, coercedIndices);

        public override Type TargetType =>
            _indexer?.PropertyType ?? ((Array)_target).GetType().GetElementType();

        private int[] ArrayIndices()
        {
            var result = new int[_indices.Count];
            for (var i = 0; i < _indices.Count; i++)
                result[i] = (int)NumericConversions.ChangeType(_indices[i].Value, typeof(int));
            return result;
        }

        public override EvalValue Get()
        {
            object value;
            if (_indexer == null)
                value = ((Array)_target).GetValue(ArrayIndices());
            else
                value = _indexer.GetValue(_target, _coercedIndices);
            return value == null ? EvalValue.Null(TargetType) : EvalValue.Of(value, TargetType);
        }

        public override void Set(EvalValue value, TextSpan span)
        {
            var converted = CoerceForAssignment(value, TargetType, span);
            if (_indexer == null)
            {
                ((Array)_target).SetValue(converted, ArrayIndices());
                return;
            }
            if (_indexer.SetMethod == null)
                throw new PraxisBindException(ErrorCodes.ReadOnlyTarget,
                    $"indexer on {_target.GetType().Name} is read-only (no setter)", span);
            _indexer.SetValue(_target, converted, _coercedIndices);
        }
    }
}
