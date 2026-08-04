// §10.2.11: the constant 300 does not fit in a byte, so the constant-expression conversion fails (CS0031)
byte x = 1;
x += 300;
return x;
