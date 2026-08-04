// §12.21.4: uint is not implicitly convertible to int, so the compound assignment is invalid (CS0266)
int x = 1;
x += 1u;
return x;
