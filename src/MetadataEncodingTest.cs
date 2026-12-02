using System;
using NetFmExperimental;
class MetadataEncodingTest {
  static int Main() {
    string[,] examples={{"Äåòñêèå ïåñíè","Детские песни"},{"Êòî æå òàêèå ïòè÷êè","Кто же такие птички"},{"Björk — Jóga","Björk — Jóga"},{"Голубой вагон","Голубой вагон"},{"Ý. Óñïåíñêèé - Ãîëóáîé âàãîí","Э. Успенский - Голубой вагон"}};
    for(int i=0;i<examples.GetLength(0);i++) if(MetadataEncoding.Repair(examples[i,0])!=examples[i,1]) {Console.WriteLine("FAIL case "+i);return 1;}
    Console.WriteLine("PASS: Android-compatible CP1251 mojibake repair and unmodified correct text");return 0;
  }
}
