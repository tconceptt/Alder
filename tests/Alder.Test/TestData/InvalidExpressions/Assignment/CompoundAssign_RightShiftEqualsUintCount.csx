// §12.11: predefined shift operators require a count that implicitly converts to int; uint does not (CS0019)
int x = 8;
x >>= 1u;
return x;
