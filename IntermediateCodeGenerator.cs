static class IntermediateCodeGenerator
{
    enum ValType { Whole, Dec, Bool }

    static List<Quadruple> quads = [];
    static Dictionary<string, (bool isWhole, int declLine)> symtab = [];
    static Dictionary<string, ValType> tempTypes = [];
    static int tempCount;
    static int labelCount;

    public static Dictionary<string, string> GetTempTypes()
    {
        return tempTypes.ToDictionary(kv => kv.Key, kv => kv.Value.ToString());
    }

    public static List<Quadruple> Generate(SyntaxNode root, Dictionary<string, (bool isWhole, int declLine)> symbols)
    {
        quads = [];
        symtab = new Dictionary<string, (bool isWhole, int declLine)>(symbols);
        tempTypes = [];
        tempCount = 0;
        labelCount = 0;
        VisitPrograma(root);
        return new List<Quadruple>(quads);
    }

    static string NewTemp(ValType type)
    {
        tempCount++;
        string temp = $"t{tempCount}";
        tempTypes[temp] = type;
        return temp;
    }

    static string NewLabel()
    {
        labelCount++;
        return $"L{labelCount}";
    }

    static void Emit(string op, string arg1 = "-", string arg2 = "-", string result = "-")
    {
        quads.Add(new Quadruple(op, arg1, arg2, result));
    }

    static string ConvertToDec(string place, ValType type)
    {
        if (type == ValType.Dec)
            return place;
        string temp = NewTemp(ValType.Dec);
        Emit("WHOLE2DEC", place, "-", temp);
        return temp;
    }

    static void VisitPrograma(SyntaxNode node)
    {
        Emit("START");
        foreach (SyntaxNode child in node.children)
            if (child.label == "Lineas")
                VisitLineas(child);
        Emit("END");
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
        // El tipo autoritativo sale de la tabla de simbolos, no de la sintaxis.
        if (node.children.Count < 2)
            return;
        string name = node.children[1].token?.lexeme ?? "";
        if (!symtab.TryGetValue(name, out var info))
            return;
        Emit("DECLARE", info.isWhole ? "whole" : "dec", "-", name);
    }

    static void VisitAsignacion(SyntaxNode node)
    {
        // children: [id, =, Expresion]
        if (node.children.Count < 3)
            return;
        string name = node.children[0].token?.lexeme ?? "";
        if (!symtab.TryGetValue(name, out var info))
            return;
        (string srcPlace, ValType srcType) = GenExpresion(node.children[2]);
        if (!info.isWhole && srcType == ValType.Whole)
            srcPlace = ConvertToDec(srcPlace, srcType);
        Emit("=", srcPlace, "-", name);
    }

    static void VisitEntrada(SyntaxNode node)
    {
        // children: [gets, id]
        if (node.children.Count < 2)
            return;
        string name = node.children[1].token?.lexeme ?? "";
        if (!symtab.ContainsKey(name))
            return;
        Emit("READ", "-", "-", name);
    }

    static void VisitSalida(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
        {
            if (child.label != "ElemSalida")
                continue;
            VisitElemSalida(child);
        }
    }

    static void VisitElemSalida(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.children)
        {
            if (child.label == TokenType.STRING.ToString())
            {
                Emit("WRITE", child.token?.lexeme ?? "", "-", "-");
                return;
            }
            if (child.label == "Expresion")
            {
                (string src, _) = GenExpresion(child);
                Emit("WRITE", src, "-", "-");
                return;
            }
        }
    }

    static void VisitCondicional(SyntaxNode node)
    {
        List<SyntaxNode> conds = [];
        List<SyntaxNode> blocks = [];
        foreach (SyntaxNode child in node.children)
        {
            if (child.label == "Condicion")
                conds.Add(child);
            else if (child.label == "Lineas")
                blocks.Add(child);
        }
        SyntaxNode? elseBlock = blocks.Count > conds.Count ? blocks[^1] : null;
        int branchCount = conds.Count;

        string endLabel = NewLabel();
        for (int i = 0; i < branchCount; i++)
        {
            bool isLast = i == branchCount - 1;
            if (isLast && elseBlock == null)
            {
                string condTemp = GenCondicion(conds[i]);
                Emit("IF_FALSE", condTemp, "-", endLabel);
                VisitLineas(blocks[i]);
            }
            else
            {
                string nextLabel = NewLabel();
                string condTemp = GenCondicion(conds[i]);
                Emit("IF_FALSE", condTemp, "-", nextLabel);
                VisitLineas(blocks[i]);
                Emit("GOTO", "-", "-", endLabel);
                Emit("LABEL", "-", "-", nextLabel);
            }
        }
        if (elseBlock != null)
            VisitLineas(elseBlock);
        Emit("LABEL", "-", "-", endLabel);
    }

    static void VisitCicloWhile(SyntaxNode node)
    {
        SyntaxNode? cond = null;
        SyntaxNode? body = null;
        foreach (SyntaxNode child in node.children)
        {
            if (child.label == "Condicion")
                cond = child;
            else if (child.label == "Lineas")
                body = child;
        }
        if (cond == null || body == null)
            return;
        string startLabel = NewLabel();
        string endLabel = NewLabel();
        Emit("LABEL", "-", "-", startLabel);
        string condTemp = GenCondicion(cond);
        Emit("IF_FALSE", condTemp, "-", endLabel);
        VisitLineas(body);
        Emit("GOTO", "-", "-", startLabel);
        Emit("LABEL", "-", "-", endLabel);
    }

    static string GenCondicion(SyntaxNode node)
    {
        // children: [Expresion, relop, Expresion]
        (string leftPlace, ValType leftType) = GenExpresion(node.children[0]);
        string op = node.children[1].token?.lexeme ?? "?";
        (string rightPlace, ValType rightType) = GenExpresion(node.children[2]);
        if (leftType != rightType && leftType != ValType.Bool && rightType != ValType.Bool)
        {
            if (leftType == ValType.Whole)
                leftPlace = ConvertToDec(leftPlace, leftType);
            else
                rightPlace = ConvertToDec(rightPlace, rightType);
        }
        string temp = NewTemp(ValType.Bool);
        Emit(op, leftPlace, rightPlace, temp);
        return temp;
    }

    static (string place, ValType type) GenExpresion(SyntaxNode node)
    {
        if (node.children.Count == 1)
        {
            SyntaxNode child = node.children[0];
            if (child.label == "Expresion")
                return GenExpresion(child);
            if (child.label == "Termino")
                return GenTermino(child);
            return GenFactor(child);
        }
        // [operando, operador, operando]
        (string leftPlace, ValType leftType) = node.children[0].label == "Expresion"
            ? GenExpresion(node.children[0])
            : GenTermino(node.children[0]);
        string op = node.children[1].token?.lexeme ?? "?";
        (string rightPlace, ValType rightType) = GenTermino(node.children[2]);
        if (leftType != rightType)
        {
            if (leftType == ValType.Whole)
                leftPlace = ConvertToDec(leftPlace, leftType);
            else
                rightPlace = ConvertToDec(rightPlace, rightType);
        }
        ValType resultType = (leftType == ValType.Dec || rightType == ValType.Dec) ? ValType.Dec : ValType.Whole;
        string temp = NewTemp(resultType);
        Emit(op, leftPlace, rightPlace, temp);
        return (temp, resultType);
    }

    static (string place, ValType type) GenTermino(SyntaxNode node)
    {
        if (node.children.Count == 1)
        {
            SyntaxNode child = node.children[0];
            if (child.label == "Termino")
                return GenTermino(child);
            if (child.label == "Factor")
                return GenFactor(child);
            return GenExpresion(child);
        }
        (string leftPlace, ValType leftType) = node.children[0].label == "Termino"
            ? GenTermino(node.children[0])
            : GenFactor(node.children[0]);
        string op = node.children[1].token?.lexeme ?? "?";
        (string rightPlace, ValType rightType) = GenFactor(node.children[2]);
        if (leftType != rightType)
        {
            if (leftType == ValType.Whole)
                leftPlace = ConvertToDec(leftPlace, leftType);
            else
                rightPlace = ConvertToDec(rightPlace, rightType);
        }
        ValType resultType = (leftType == ValType.Dec || rightType == ValType.Dec) ? ValType.Dec : ValType.Whole;
        string temp = NewTemp(resultType);
        Emit(op, leftPlace, rightPlace, temp);
        return (temp, resultType);
    }

    static (string place, ValType type) GenFactor(SyntaxNode node)
    {
        if (node.children.Count == 1)
        {
            SyntaxNode leaf = node.children[0];
            if (leaf.token == null)
                return ("", ValType.Whole);
            switch (leaf.token.type)
            {
                case TokenType.INT:
                    return (leaf.token.lexeme, ValType.Whole);
                case TokenType.REAL:
                    return (leaf.token.lexeme, ValType.Dec);
                case TokenType.IDENTIFIER:
                    string name = leaf.token.lexeme;
                    if (tempTypes.TryGetValue(name, out ValType tempType))
                        return (name, tempType);
                    if (symtab.TryGetValue(name, out var info))
                        return (name, info.isWhole ? ValType.Whole : ValType.Dec);
                    return (name, ValType.Whole);
                default:
                    return (leaf.token.lexeme, ValType.Whole);
            }
        }
        // '(' Expresion ')'
        foreach (SyntaxNode child in node.children)
            if (child.label == "Expresion")
                return GenExpresion(child);
        return ("", ValType.Whole);
    }
}
