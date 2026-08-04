// §12.21.4/§10.2.11: a non-constant int does not implicitly convert to short; only constants qualify (CS0266)
short x = 5;
int i = 3;
x += i;
return x;
