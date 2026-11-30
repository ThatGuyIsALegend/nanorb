class Program
{
    static void Main(string[] args)
    {
        string path = args.Length > 0 ? args[0] : "programa.nrb";
        if (!File.Exists(path))
        {
            Console.WriteLine($"Archivo fuente no encontrado: {path}");
            Console.WriteLine("Uso: dotnet run [archivo.nrb]");
            return;
        }
        string code = File.ReadAllText(path);
        code = code.Replace("\r\n", "\n"); // CAMBIO: normaliza saltos de línea Windows (\r\n) a Unix (\n)
                                           // para que el \r no se clasifique como carácter inválido (ERROR)

        List<(Token token, int line)> tokens = Tokenize(code);

        Console.WriteLine("| # | Lexema | Tipo de token | Linea |");
        Console.WriteLine("|---|--------|---------------|-------|");
        int row = 1;
        foreach ((Token token, int line) in tokens)
        {
            if (token.type == TokenType.NEWLINE || token.type == TokenType.EOF)
                continue;
            Console.WriteLine($"| {row} | {token.lexeme} | {token.type} | {line} |");
            row++;
        }

        Console.WriteLine();
        SyntaxNode? tree = Parser.Parse(tokens);
        if (tree != null)
        {
            Console.WriteLine("Analisis sintactico: ACEPTADO");
            Console.WriteLine();
            Console.WriteLine("Arbol de sintaxis:");
            Console.WriteLine(tree.ToTreeString());
            Console.WriteLine();
            List<string> semanticErrors = SemanticAnalyzer.Analyze(tree);
            if (semanticErrors.Count == 0)
            {
                Console.WriteLine("Analisis semantico: ACEPTADO");
                Console.WriteLine();
                var symbols = SemanticAnalyzer.GetSymbols();
                Console.WriteLine("Tabla de simbolos:");
                Console.WriteLine("| # | Nombre | Tipo | Linea decl |");
                Console.WriteLine("|---|--------|------|------------|");
                int symRow = 1;
                foreach (var kv in symbols.OrderBy(kv => kv.Value.declLine))
                {
                    string symType = kv.Value.isWhole ? "whole" : "dec";
                    Console.WriteLine($"| {symRow} | {kv.Key} | {symType} | {kv.Value.declLine} |");
                    symRow++;
                }
                Console.WriteLine();
                List<Quadruple> quads = IntermediateCodeGenerator.Generate(tree, symbols);
                Console.WriteLine("Codigo intermedio (cuadruplos):");
                Console.WriteLine("| # | Op | Arg1 | Arg2 | Resultado |");
                Console.WriteLine("|---|----|------|------|-----------|");
                for (int i = 0; i < quads.Count; i++)
                {
                    Quadruple q = quads[i];
                    Console.WriteLine($"| {i} | {q.op} | {q.arg1} | {q.arg2} | {q.result} |");
                }
                Console.WriteLine();
                string asm = CodeGenerator8086.Generate(
                    quads,
                    symbols,
                    IntermediateCodeGenerator.GetTempTypes());
                Console.WriteLine("Codigo objeto (Intel 8086, EMU8086):");
                Console.WriteLine(asm);
                File.WriteAllText("programa.asm", asm);
                Console.WriteLine("Archivo 'programa.asm' generado.");
            }
            else
            {
                Console.WriteLine("Analisis semantico: RECHAZADO");
                foreach (string e in semanticErrors)
                    Console.WriteLine(e);
            }
        }
        else
        {
            Console.WriteLine("Analisis sintactico: RECHAZADO");
        }
    }

    static List<(Token token, int line)> Tokenize(string code)
    {
        List<(Token token, int line)> tokens = [];
        while (code.Length > 0)
        {
            Token token = Lexer.getNextToken(code);
            int line = token.type == TokenType.NEWLINE ? Lexer.line - 1 : Lexer.line;
            tokens.Add((token, line));
            code = code.Substring(token.length);
        }
        tokens.Add((new Token("", TokenType.EOF, 0), Lexer.line));
        return tokens;
    }
}
