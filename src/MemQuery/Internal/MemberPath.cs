using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace MemQuery.Internal;

/// <summary>
/// Compila seletores de coluna (<c>e =&gt; e.A.B.C</c>) em funções null-safe que devolvem
/// <see cref="Maybe{T}"/>: se qualquer objeto intermediário for nulo, o resultado é ausente
/// em vez de <see cref="NullReferenceException"/>.
/// </summary>
/// <remarks>
/// <para>
/// Algoritmo: a árvore é reescrita em um bloco que guarda cada objeto intermediário em uma
/// variável, testa se é nulo e, se for, retorna <see cref="Maybe{T}.None"/> imediatamente.
/// <c>e.A.B.C</c> vira, em pseudocódigo:
/// <c>t0 = e; if (t0 == null) return None; t1 = t0.A; if (t1 == null) return None; t2 = t1.B; if (t2 == null) return None; return Some(t2.C);</c>
/// </para>
/// <para>
/// Métodos de extensão chamados sobre um valor nulo (<c>e.Itens.Any()</c> com <c>Itens</c> nulo) também
/// resultam em ausente.
/// </para>
/// <para>
/// Em métodos estáticos comuns (funções escalares, como <c>SqlFunctions.Coalesce(e.A.B, "x")</c>), um caminho
/// nulo dentro de um argumento anulável vira <see langword="null"/> só naquele argumento, e a função decide
/// o resultado, como uma coluna <c>NULL</c> passada a uma função SQL.
/// </para>
/// <para>
/// Lambdas aninhadas (<c>e.Itens.Any(i =&gt; ...)</c>), o lado direito de <c>&amp;&amp;</c>, <c>||</c>, <c>??</c>
/// e os ramos de <c>?:</c> não são reescritos, para preservar a avaliação em curto-circuito.
/// </para>
/// </remarks>
internal static class MemberPath
{
    public static Func<T, Maybe<TProp>> Compile<T, TProp>(Expression<Func<T, TProp>> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);

        var returnTarget = Expression.Label(typeof(Maybe<TProp>), "result");
        var rewriter = new NullSafeRewriter(returnTarget);
        var body = rewriter.Visit(selector.Body);

        var statements = new List<Expression>(rewriter.Statements)
        {
            Expression.Label(returnTarget, Expression.Call(new Func<TProp, Maybe<TProp>>(Wrap).Method, body)),
        };

        var block = Expression.Block(typeof(Maybe<TProp>), rewriter.Variables, statements);
        return Expression.Lambda<Func<T, Maybe<TProp>>>(block, selector.Parameters).Compile();
    }

    private static Maybe<TValue> Wrap<TValue>(TValue value) => Maybe<TValue>.Some(value);

    private static bool CanBeNull(Type type) => !type.IsValueType || Nullable.GetUnderlyingType(type) is not null;

    private sealed class NullSafeRewriter(LabelTarget returnTarget) : ExpressionVisitor
    {
        public List<ParameterExpression> Variables { get; } = [];

        public List<Expression> Statements { get; } = [];

        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Expression is null)
            {
                return node;
            }

            var target = Visit(node.Expression);

            // Nullable<T>.HasValue nunca falha: não exige checagem de nulo.
            var isHasValue = Nullable.GetUnderlyingType(target.Type) is not null
                && node.Member.Name == nameof(Nullable<int>.HasValue);

            return node.Update(isHasValue ? target : Checked(target));
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Object is null)
            {
                return node.Method.IsDefined(typeof(ExtensionAttribute), inherit: false) && node.Arguments.Count > 0
                    ? VisitExtensionCall(node)
                    : VisitStaticCall(node);
            }

            var target = Visit(node.Object);
            var isSafeOnNullable = Nullable.GetUnderlyingType(target.Type) is not null
                && node.Method.Name is nameof(Nullable<int>.GetValueOrDefault) or nameof(Nullable<int>.HasValue);

            return node.Update(isSafeOnNullable ? target : Checked(target), Visit(node.Arguments));
        }

        // Método de extensão (e.Itens.Any()): o "this" nulo também torna o valor ausente,
        // como se fosse um método de instância. Métodos estáticos comuns não são afetados.
        private MethodCallExpression VisitExtensionCall(MethodCallExpression node)
        {
            var arguments = new Expression[node.Arguments.Count];
            arguments[0] = Checked(Visit(node.Arguments[0]));
            for (var i = 1; i < arguments.Length; i++)
            {
                arguments[i] = Visit(node.Arguments[i]);
            }

            return node.Update(null, arguments);
        }

        // Função escalar (método estático comum, como SqlFunctions.Coalesce): um caminho nulo dentro de um
        // argumento anulável vira NULL só naquele argumento, como uma coluna NULL passada a uma função SQL.
        private MethodCallExpression VisitStaticCall(MethodCallExpression node)
        {
            var args = new Expression[node.Arguments.Count];
            for (var i = 0; i < args.Length; i++)
            {
                var argument = node.Arguments[i];
                args[i] = argument is NewArrayExpression || !CanBeNull(argument.Type) ? Visit(argument) : NullPropagating(argument);
            }

            return node.Update(null, args);
        }

        // params de funções escalares (Concat(a, b, c)): cada elemento é um argumento independente.
        protected override Expression VisitNewArray(NewArrayExpression node)
            => node.NodeType == ExpressionType.NewArrayInit
                ? node.Update([.. node.Expressions.Select(e => CanBeNull(e.Type) ? NullPropagating(e) : Visit(e))])
                : base.VisitNewArray(node);

        protected override Expression VisitLambda<TDelegate>(Expression<TDelegate> node) => node;

        protected override Expression VisitBinary(BinaryExpression node)
        {
            if (node.NodeType is ExpressionType.AndAlso or ExpressionType.OrElse or ExpressionType.Coalesce)
            {
                return node.Update(Visit(node.Left), node.Conversion, node.Right);
            }

            return base.VisitBinary(node);
        }

        protected override Expression VisitConditional(ConditionalExpression node)
            => node.Update(Visit(node.Test), node.IfTrue, node.IfFalse);

        // Avalia a expressão em um bloco próprio: se um objeto intermediário for nulo, o bloco vale null
        // (em vez de abandonar a coluna inteira).
        private static Expression NullPropagating(Expression argument)
        {
            var label = Expression.Label(argument.Type, "argument");
            var inner = new NullSafeRewriter(label);
            var body = inner.Visit(argument);
            if (inner.Statements.Count == 0)
            {
                return body;
            }

            return Expression.Block(argument.Type, inner.Variables, [.. inner.Statements, Expression.Label(label, body)]);
        }

        private ParameterExpression Checked(Expression value)
        {
            var variable = Expression.Variable(value.Type);
            Variables.Add(variable);
            Statements.Add(Expression.Assign(variable, value));

            if (CanBeNull(value.Type))
            {
                Statements.Add(Expression.IfThen(
                    Expression.Equal(variable, Expression.Constant(null, value.Type)),
                    Expression.Return(returnTarget, Expression.Default(returnTarget.Type))));
            }

            return variable;
        }
    }
}
