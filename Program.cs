class Program
{
    static void Main(string[] args)
    {
        string code = """
              start
                whole edad
                whole cantidad
                whole contador
                dec precio
                dec subtotal
                dec envio
                dec total
                dec promedio
                puts "Ingresa tu edad"
                gets edad
                puts "Ingresa precio unitario"
                gets precio
                puts "Ingresa cantidad"
                gets cantidad
                subtotal = precio * cantidad
                envio = 10.0 / 2.0
                total = (subtotal + envio) * 1.1 - 2.0
                contador = 0
                while contador < cantidad
                  contador = contador + 1
                  puts "Articulo", contador
                end
                if cantidad != 0
                  promedio = total / cantidad
                  puts "Promedio por articulo", promedio
                end
                if edad == 18
                  puts "Tienes 18 justos"
                elsif edad < 18
                  puts "Eres menor de edad"
                else
                  puts "Eres mayor de edad"
                end
                if total <= 100.0
                  puts "Total bajo"
                end
                if total > 500.0
                  puts "Total alto"
                end
                if edad >= 18
                  puts "Puedes comprar sin permiso"
                end
                finish
              """;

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
                List<Quadruple> quads = IntermediateCodeGenerator.Generate(tree, SemanticAnalyzer.GetSymbols());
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
                    SemanticAnalyzer.GetSymbols(),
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
