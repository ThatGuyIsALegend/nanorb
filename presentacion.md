# NanoRB — Material para presentación

Compilador de un lenguaje estilo Ruby en .NET 10. Pipeline:
`código → Lexer (DFA) → tokens → Parser LL(1) → SyntaxNode → SemanticAnalyzer → cuádruplos → ASM 8086 (EMU8086)`.
Driver: `Program.cs:16-60`. Demo: `dotnet run [archivo.nrb]` (por defecto `programa.nrb`).

---

## 1. Tokens (`TokenType.cs`, `Token.cs`)

| Tipo | Lexema | Cómo se reconoce |
|---|---|---|
| `IDENTIFIER` | `[A-Za-z][A-Za-z0-9]*` | DFA `S1 → S100`, luego `getReserved()` lo reescribe |
| `NEWLINE` | `\n` | `S0 → S101` directo; comentarios `#...` también lo generan (`S10`) |
| `INT` | `[0-9]+` | `S2 → S102` |
| `REAL` | `[0-9]+\.[0-9]+` | `S2 → S3 → S4 → S103` (el `.` solo vale entre dígitos) |
| `STRING` | `" ... "` | `S5 → S104` (todo hasta el `"` de cierre) |
| `ASIGNATION` | `=` | `S6 → S105` |
| `EQUALITY` | `==` | `S6 → S106` |
| `INEQUALITY` | `!=` | `S7 → S107` (`!` sola = error `S503`) |
| `LESS_THAN` / `LESS_OR_EQUAL_THAN` | `<` / `<=` | `S8 → S108 / S109` |
| `GREATER_THAN` / `GREATER_OR_EQUAL_THAN` | `>` / `>=` | `S9 → S110 / S111` |
| `SUM`, `SUBSTRACTION`, `MULTIPLICATION`, `DIVISION` | `+ - * /` | `S0 → S112..S115` directo |
| `OPENING_PARENTHESIS`, `CLOSING_PARENTHESIS`, `COMA` | `( ) ,` | `S0 → S116..S118` directo |
| `RESERVED_*` | `start finish whole dec if elsif else end while gets puts` | NO tienen estado final: son `IDENTIFIER` reescritos por `getReserved()` (`Lexer.cs:88-114`). Para agregar keyword: append en `TokenType` + entrada en `getReserved()` |
| `ERROR` | cualquier otro | `S500–S503` (ver §3) |
| `EOF` | sintético `""` | lo inventa `Program.cs:85`, no viene del DFA |

> Invariante frágil: `FinalStateToTokenType = (int)state - (int)S100` (`Lexer.cs:41`). El orden `IDENTIFIER..COMA` debe ir en lockstep con `S100..S118` (`State.cs`, `TokenType.cs`). Solo hacer append. Misma regla para filas/columnas de la matriz.

---

## 2. Clases de carácter (`CharacterClass.cs`, `Lexer.cs:44-86`)

Orden de columnas de la matriz (índice = `(int)CharacterClass`):

`CHAR, NEWLINE, DIGIT, APOSTROPHE("), EQUAL(=), EXCLAMATION(!), LESS_THAN(<), GREATER_THAN(>), PLUS(+), MINUS(-), STAR(*), SLASH(/), OPENING_PARENTHESIS((), CLOSING_PARENTHESIS()), COMA(,), PERIOD(.), POUND_SIGN(#), ASCII, OTHER_CHAR, TAB, SPACE`

Notas para exponer:
- `CHAR = IsLetter`, `DIGIT = IsDigit`. `ASCII` hoy nadie lo genera (todo lo raro cae a `OTHER_CHAR` → `S500`).
- `SPACE/TAB` en `S0` se auto-consumen (`S0 → S0`); el `lexeme.Trim()` (`Lexer.cs:179`) los limpia.
- `#` entra a `S10` (comentario): todo loop en `S10` salvo `NEWLINE → S101` y `EOF → NEWLINE`.

---

## 3. Matriz de transiciones (`Lexer.cs:3-16`)

Filas = `State` (`S0..S10`), columnas = `CharacterClass` en el orden de §2.

```
S0 : S1  S101 S2  S5  S6  S7  S8  S9  S112 S113 S114 S115 S116 S117 S118 S500 S10  S500 S500 S0   S0
S1 : S1  S100 S1  S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100 S100
S2 : S102 S102 S2  S102 S102 S102 S102 S102 S102 S102 S102 S102 S102 S102 S102 S3   S102 S102 S102 S102 S102
S3 : S501 S501 S4  S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501 S501
S4 : S103 S103 S4  S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103 S103
S5 : S5  S502 S5  S104 S5  S5  S5  S5  S5  S5  S5  S5  S5  S5  S5  S5   S5   S5   S5   S5   S5
S6 : S105 S105 S105 S105 S106 S105 S105 S105 S105 S105 S105 S105 S105 S105 S105 S105 S105 S105 S105 S105 S105
S7 : S503 S503 S503 S503 S107 S503 S503 S503 S503 S503 S503 S503 S503 S503 S503 S503 S503 S503 S503 S503 S503
S8 : S108 S108 S108 S108 S109 S108 S108 S108 S108 S108 S108 S108 S108 S108 S108 S108 S108 S108 S108 S108 S108
S9 : S110 S110 S110 S110 S111 S110 S110 S110 S110 S110 S110 S110 S110 S110 S110 S110 S110 S110 S110 S110 S110
S10: S10 S101 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10 S10
```

Finales: `S100–S118` → token (offset sobre `S100`); `S500–S503` → `ERROR` (`Lexer.cs:25-42`).
No-finales que hay que completar si agregas columna/fila: `S0–S10`, `S500–S503` (trampa, sin salida útil).

Lookahead / rollback (`Lexer.cs:151-176`): `S101, S104, S106, S107, S109, S111, S112–S118, S500–S503` **consumen** el carácter; cualquier otro final hace rollback de 1 char (ese char era del siguiente token) y `line--` si era `\n`.

---

## 4. Autómata (para dibujar en pizarrón / slides)

```
        letra        dígito        "              =/!/</>          + - * / ( ) , \n        #          otro / EOF
S0 ──→ S1 ──→ S2 ──→ S5 ──→ S6/S7/S8/S9 ──→ S112..S118 / S101 ──→ S10 ──→ S500
S1 ─letra/dígito→ S1 ─otro→ [S100 ID]          S2 ─dígito→ S2 ─.→ S3 ─dígito→ S4 ─dígito→ S4 ─otro→ [S102 INT / S103 REAL]
                                                              S3 ─no-dígito→ [S501 ERR]   S5 ─"→ [S104 STR]   S5 ─\n→ [S502 ERR]
S6 ─=→ [S106 ==] ─otro→ [S105 =]              S7 ─=→ [S107 !=] ─otro→ [S503 ERR]
S8 ─=→ [S109 <=] ─otro→ [S108 <]              S9 ─=→ [S111 >=] ─otro→ [S110 >]
S10 (#comentario) ─todo→ S10 ─\n→ [S101 NEWLINE] ─EOF→ NEWLINE
```

Mermaid (pegar en slide con soporte Mermaid):

```mermaid
flowchart LR
  S0 -->|letra| S1 -->|fin| F100([ID])
  S0 -->|dígito| S2 -->|fin| F102([INT])
  S2 -->|.| S3 -->|dígito| S4 -->|fin| F103([REAL])
  S0 -->|"| S5 -->|"| F104([STRING])
  S0 -->|=| S6 -->|=| F106([==])
  S6 -->|otro| F105([=])
  S0 -->|!| S7 -->|=| F107([!=])
  S0 -->|<| S8 -->|=| F109([<=])
  S8 -->|otro| F108([<])
  S0 -->|>| S9 -->|=| F111([>=])
  S9 -->|otro| F110([>])
  S0 -->|+#todo| S10 -->|newline| F101([NEWLINE])
```

---

## 5. Gramática LL(1) real (extraída de `Parser.cs`)

```
Programa    → START NEWLINE Lineas FINISH NEWLINE* EOF
Lineas      → ( Linea )*                        ; para ante seguidores o EOF
Linea       → NEWLINE | Instruccion NEWLINE
Instruccion → Declaracion | Asignacion | Entrada | Salida | Condicional | CicloWhile
Declaracion → (whole | dec) id
Asignacion  → id = Expresion
Entrada     → gets id
Salida      → puts ElemSalida (, ElemSalida)*
ElemSalida  → STRING | Expresion
Condicional → if Condicion NEWLINE Lineas (elsif Condicion NEWLINE Lineas)* (else NEWLINE Lineas)? end
CicloWhile  → while Condicion NEWLINE Lineas end
Condicion   → Expresion op-rel Expresion        ; op-rel: < <= > >= == !=
Expresion   → Termino Expresion'
Expresion'  → + Termino Expresion' | - Termino Expresion' | ε
Termino     → Factor Termino'
Termino'    → * Factor Termino' | / Factor Termino' | ε
Factor      → ( Expresion ) | id | INT | REAL
```

> Eliminación de recursión izquierda: la forma original `Expresion → Expresion + Termino | Expresion - Termino | Termino`
> (y análogo en `Termino`) no es LL(1) — con `FIRST` solapados el parser no decide con 1 token y
> la recursión directa lo colgaría. Se elimina con colas `Expresion'` / `Termino'`.
> En código no hay métodos `Expresion'` / `Termino'`: se implementan como bucles
> `while(Look is SUM/SUB...)` (`Parser.cs:248`) y `while(Look is MUL/DIV...)` (`Parser.cs:268`)
> que anidan a la izquierda. La notación `((+|-) Termino)*` es la misma idea en EBNF.

Llamadas en código: `Programa:27, Lineas:41, Linea:79, Instruccion:121, Declaracion:142, Asignacion:153, Entrada:162, Salida:171, Condicional:193, CicloWhile:217, Condicion:228, Expresion:245, Termino:265, Factor:286`.

---

## 6. FIRST / FOLLOW / tabla predictiva (lo que preguntan siempre)

| Regla / punto | FIRST (para predecir) | FOLLOW (para parar) |
|---|---|---|
| `Linea` (`IsPrimerosLinea`, `Parser.cs:67`) | `NEWLINE whole dec id gets puts if while` | según llamador |
| `Instruccion` (`switch`, `Parser.cs:123`) | `whole/dec→Decl, id→Asig, gets→Entr, puts→Sal, if→Cond, while→While` | — |
| `Declaracion` | `{whole, dec}` | `NEWLINE` |
| `Expresion/Termino/Factor` | `Factor: {(, id, INT, REAL}`, `FIRST(Expresion')={+,-,ε}`, `FIRST(Termino')={*,/,ε}` | `FOLLOW(Expresion')=FOLLOW(Expresion)`: `op-rel, ), ,, NEWLINE, elsif/else/end/finish`; `FOLLOW(Termino')=FOLLOW(Termino)`: `+ -, ...` (lo de arriba) |
| `Lineas(seguidores)` | hereda `FIRST(Linea)` | **el parámetro**: `Programa:[FINISH]`, `if:[ELSIF,ELSE,END,FINISH]`, `while:[END,FINISH]` |

Tabla LL(1) = los `switch/if`: si dos ramas compartieran token inicial, la gramática dejaría de ser LL(1). La precedencia `* /` sobre `+ -` NO usa tabla: sale gratis de la jerarquía `Expresion → Termino Expresion' → Factor Termino'` (lo de abajo ata más fuerte). Asociatividad izquierda = bucles `while(Look is SUM/SUB...)` que anidan a la izquierda (implementan `Expresion'` / `Termino'` sin recursión).

---

## 7. Motor LL(1): `Look / Check / Expect / Advance`

| Pieza | Código | Qué hace |
|---|---|---|
| `Look` | `Parser.cs:7` `tokens[position].token` | lookahead de 1, **sin consumir**. Toda decisión lo lee |
| `Check(T)` | `Parser.cs:306` | `Look.type == T`. Solo mira. Usado en `while/if` y parada de `Lineas` |
| `Advance()` | `Parser.cs:308` | devuelve `(token,line)` y `position++`, **topeado en EOF** (`Parser.cs:311`) para no salir del arreglo |
| `Expect(T)` | `Parser.cs:316` | si `Look != T` → `throw`; si sí → `Leaf(Advance())`. Verifica + consume + crea hoja |
| `Leaf` vs nodo | `Parser.cs:301`, `SyntaxNode.cs` | hoja = terminal consumido (`token != null`, sin hijos); nodo = `new("Regla")` con `token=null` + `children`. `Linea` e `Instruccion` son paso directo (sin wrapper) para mantener el AST limpio; el semántico cuenta con eso (`SemanticAnalyzer.cs:28-44`) |

---

## 8. Errores y modo pánico (punto fuerte para defender)

1. `Expect` falla → `SyntaxErrorException("se esperaba X, se encontró Y", línea)` (`Parser.cs:323`).
2. `Linea` lo captura (`Parser.cs:90`): reporta, `errorCount++`, `Synchronize()`, retorna `null` (esa línea no entra al árbol, pero se sigue).
3. `Synchronize` (`Parser.cs:103`): descarta hasta `NEWLINE` (lo consume) o `END/ELSIF/ELSE/FINISH` (los deja, **sin consumir**, para que el dueño del bloque decida).
4. `Lineas` tiene segunda red (`Parser.cs:52`): si el token ni abre línea ni es seguidor (ej. `end` huérfano, `*` suelto), reporta + `Advance()` forzado (garantiza progreso, evita loop infinito cuando `Synchronize` se detiene sin consumir) + `Synchronize()`.

Demo de 10 segundos: `x = 2 + * 3` → error en `Factor` (`se esperaba id, num...`), se salta hasta el `\n`, la siguiente línea `puts x` sí parsea. Sin esto, un `*` abortaría todo el archivo.

---

## 9. Ejemplo mínimo de derivación (para pizarrón)

Entrada: `start / whole x / x = 2 + 3 * 4 / finish`

```
Programa → START NEWLINE Lineas FINISH
Lineas   → Declaracion Asignacion            (para ante FINISH sin consumirlo)
Decl     → whole x
Asig     → x = Expresion
Expr     → Termino Expresion' → 2 + (3*4)  ; Expresion' → + Termino Expresion', con Expresion' → ε al final; el * queda más profundo en Termino' = se evalúa antes
```

Árbol (`SyntaxNode.ToTreeString`, `SyntaxNode.cs:20`): `Programa > {START, Lineas > {Declaracion, Asignacion > {id, =, Expresion > ...}}, FINISH}`. De ahí: semántico chequea tipos `whole/dec` → cuádruplos (`DECLARE, =, +, *, WRITE, IF_FALSE, GOTO...`) → ASM 8086 a `programa.asm`.

---

## 10. Checklist de preguntas del jurado

- ¿Por qué LL(1)? Un token basta porque cada `switch` tiene ramas con `FIRST` disjuntos.
- ¿Dónde está la tabla LL? En los `switch/while/if` sobre `Look`, no en archivo aparte.
- ¿Qué pasa si agrego keyword/operador? DFA: columna/fila nueva + `TokenType` por append + `getReserved()`; parser: `FIRST` + `case` + `Expect`.
- ¿Por qué `Lineas` recibe seguidores? Para reusar el mismo bucle en programa, `if` y `while` sin que el bloque interno se coma el cerrador del externo.
- ¿Blancos/comentarios? `SPACE/TAB` se auto-lazan en `S0`; `#...` va a `S10` y regresa como `NEWLINE` (línea vacía que `Linea` ignora).
