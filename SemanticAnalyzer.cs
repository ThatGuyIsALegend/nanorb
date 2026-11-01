static class SemanticAnalyzer
{
    enum NumType { Invalid, Whole, Dec }

    static Dictionary<string, (bool isWhole, int declLine)> symbols = [];
    static List<string> errors = [];

    public static List<string> Analyze(SyntaxNode root)
    {
        symbols.Clear();
        errors.Clear();
        VisitPrograma(root);
        return new List<string>(errors);
    }

    public static Dictionary<string, (bool isWhole, int declLine)> GetSymbols()
    {
        return new Dictionary<string, (bool isWhole, int declLine)>(symbols);
    }

    static void VisitPrograma(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
            if (child.label == "Lineas")
                VisitLineas(child);
    }

    static void VisitLineas(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
            VisitInstruccion(child);
    }

    static void VisitInstruccion(SyntaxNode node)
    {
        switch (node.label)
        {
            case "Declaracion": VisitDeclaracion(node); break;
            case "Asignacion": VisitAsignacion(node); break;
            case "Entrada": VisitEntrada(node); break;
            case "Salida": VisitSalida(node); break;
            case "Condicional": VisitCondicional(node); break;
            case "CicloWhile": VisitCicloWhile(node); break;
        }
    }

    static void VisitDeclaracion(SyntaxNode node)
    {
        // children: [tipo(whole|dec), id]
        if (node.children.Count < 2)
            return;
        SyntaxNode typeLeaf = node.children[0];
        SyntaxNode idLeaf = node.children[1];
        string name = idLeaf.token?.lexeme ?? "";
        bool isWhole = typeLeaf.label == TokenType.RESERVED_WHOLE.ToString();
        if (symbols.TryGetValue(name, out var prev))
            errors.Add($"Error semantico en linea {idLeaf.line}: variable '{name}' ya declarada en linea {prev.declLine}.");
        else
            symbols[name] = (isWhole, idLeaf.line);
    }

    static void VisitAsignacion(SyntaxNode node)
    {
        // children: [id, =, Expresion]
        if (node.children.Count < 3)
            return;
        SyntaxNode idLeaf = node.children[0];
        SyntaxNode expr = node.children[2];
        string name = idLeaf.token?.lexeme ?? "";
        NumType rhs = InferExpresion(expr);
        if (!symbols.TryGetValue(name, out var info))
        {
            errors.Add($"Error semantico en linea {idLeaf.line}: variable '{name}' no declarada.");
            return;
        }
        if (rhs == NumType.Invalid)
            return;
        if (info.isWhole && rhs == NumType.Dec)
            errors.Add($"Error semantico en linea {idLeaf.line}: no se puede asignar valor 'dec' a variable 'whole' '{name}'.");
    }

    static void VisitEntrada(SyntaxNode node)
    {
        // children: [gets, id]
        if (node.children.Count < 2)
            return;
        SyntaxNode idLeaf = node.children[1];
        string name = idLeaf.token?.lexeme ?? "";
        if (!symbols.ContainsKey(name))
            errors.Add($"Error semantico en linea {idLeaf.line}: variable '{name}' no declarada.");
    }

    static void VisitSalida(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
            if (child.label == "ElemSalida")
                VisitElemSalida(child);
    }

    static void VisitElemSalida(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
        {
            if (child.label == TokenType.STRING.ToString())
                continue;
            if (child.label == "Expresion")
                InferExpresion(child);
        }
    }

    static void VisitCondicional(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
        {
            if (child.label == "Condicion")
                VisitCondicion(child);
            else if (child.label == "Lineas")
                VisitLineas(child);
        }
    }

    static void VisitCicloWhile(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
        {
            if (child.label == "Condicion")
                VisitCondicion(child);
            else if (child.label == "Lineas")
                VisitLineas(child);
        }
    }

    static void VisitCondicion(SyntaxNode node)
    {
        // children: [Expresion, relop, Expresion]
        foreach (SyntaxNode child in node.children)
            if (child.label == "Expresion")
                InferExpresion(child);
    }

    static NumType InferExpresion(SyntaxNode node)
    {
        NumType result = NumType.Invalid;
        bool first = true;
        foreach (SyntaxNode child in node.children)
        {
            NumType t = child.label switch
            {
                "Expresion" => InferExpresion(child),
                "Termino" => InferTermino(child),
                _ => NumType.Invalid, // operadores
            };
            if (child.label != "Expresion" && child.label != "Termino")
                continue;
            result = first ? t : Widen(result, t);
            first = false;
        }
        return result;
    }

    static NumType InferTermino(SyntaxNode node)
    {
        NumType result = NumType.Invalid;
        bool first = true;
        foreach (SyntaxNode child in node.children)
        {
            if (child.label != "Termino" && child.label != "Factor")
                continue;
            NumType t = child.label == "Termino" ? InferTermino(child) : InferFactor(child);
            result = first ? t : Widen(result, t);
            first = false;
        }
        return result;
    }

    static NumType InferFactor(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
        {
            if (child.label == "Expresion")
                return InferExpresion(child);
            if (child.token == null)
                continue;
            switch (child.token.type)
            {
                case TokenType.INT:
                    return NumType.Whole;
                case TokenType.REAL:
                    return NumType.Dec;
                case TokenType.IDENTIFIER:
                    string name = child.token.lexeme;
                    if (!symbols.TryGetValue(name, out var info))
                    {
                        errors.Add($"Error semantico en linea {child.line}: variable '{name}' no declarada.");
                        return NumType.Invalid;
                    }
                    return info.isWhole ? NumType.Whole : NumType.Dec;
                case TokenType.STRING:
                    errors.Add($"Error semantico en linea {child.line}: cadena no permitida en expresion numerica.");
                    return NumType.Invalid;
            }
        }
        return NumType.Invalid;
    }

    static NumType Widen(NumType a, NumType b)
    {
        if (a == NumType.Invalid || b == NumType.Invalid)
            return NumType.Invalid;
        return (a == NumType.Dec || b == NumType.Dec) ? NumType.Dec : NumType.Whole;
    }
}
