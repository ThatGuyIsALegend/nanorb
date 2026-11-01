static class IntermediateCodeGenerator
{
    static List<Quadruple> quads = [];
    static int tempCount;
    static int labelCount;

    public static List<Quadruple> Generate(SyntaxNode root)
    {
        quads = [];
        tempCount = 0;
        labelCount = 0;
        VisitPrograma(root);
        return new List<Quadruple>(quads);
    }

    static string NewTemp()
    {
        tempCount++;
        return $"t{tempCount}";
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
        if (node.children.Count < 2)
            return;
        string type = node.children[0].token?.lexeme ?? "";
        string name = node.children[1].token?.lexeme ?? "";
        Emit("DECLARE", type, "-", name);
    }

    static void VisitAsignacion(SyntaxNode node)
    {
        // children: [id, =, Expresion]
        if (node.children.Count < 3)
            return;
        string name = node.children[0].token?.lexeme ?? "";
        string src = GenExpresion(node.children[2]);
        Emit("=", src, "-", name);
    }

    static void VisitEntrada(SyntaxNode node)
    {
        // children: [gets, id]
        if (node.children.Count < 2)
            return;
        string name = node.children[1].token?.lexeme ?? "";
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
                string src = GenExpresion(child);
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
        string left = GenExpresion(node.children[0]);
        string op = node.children[1].token?.lexeme ?? "?";
        string right = GenExpresion(node.children[2]);
        string temp = NewTemp();
        Emit(op, left, right, temp);
        return temp;
    }

    static string GenExpresion(SyntaxNode node)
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
        string left = node.children[0].label == "Expresion"
            ? GenExpresion(node.children[0])
            : GenTermino(node.children[0]);
        string op = node.children[1].token?.lexeme ?? "?";
        string right = GenTermino(node.children[2]);
        string temp = NewTemp();
        Emit(op, left, right, temp);
        return temp;
    }

    static string GenTermino(SyntaxNode node)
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
        string left = node.children[0].label == "Termino"
            ? GenTermino(node.children[0])
            : GenFactor(node.children[0]);
        string op = node.children[1].token?.lexeme ?? "?";
        string right = GenFactor(node.children[2]);
        string temp = NewTemp();
        Emit(op, left, right, temp);
        return temp;
    }

    static string GenFactor(SyntaxNode node)
    {
        if (node.children.Count == 1)
            return node.children[0].token?.lexeme ?? "";
        // '(' Expresion ')'
        foreach (SyntaxNode child in node.children)
            if (child.label == "Expresion")
                return GenExpresion(child);
        return "";
    }
}
