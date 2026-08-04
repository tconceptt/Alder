// §12.21.4: double is not implicitly convertible to int, so the compound assignment is invalid (CS0266)
int x = 1;
x += 1.9;
return x;
