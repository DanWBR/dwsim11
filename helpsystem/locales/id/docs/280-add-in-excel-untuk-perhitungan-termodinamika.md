# Add-In Excel untuk Perhitungan Termodinamika

#### Pendahuluan

Add-In Excel DWSIM mengekspos beberapa rutin perhitungan properti termodinamika internal ke Microsoft Excel, termasuk:

- Properti Senyawa Tunggal (misalnya Titik Didih, Kapasitas Panas, Viskositas...)

- Properti Campuran Satu Fasa (misalnya Entalpi, Entropi, Massa Molar, Konduktivitas Termal, Viskositas...)

- Kalkulator Flash Pressure-Temperature, Pressure-Enthalpy, Pressure-Entropy, Pressure-VaporFraction dan Temperature-VaporFraction, dengan algoritma pilihan Anda

- A flash that returns the properties of each phase that it finds (FlashProps)

- Fungsi bantu lainnya

Fungsionalitas perhitungan properti dan kesetimbangan kini tersedia di Excel seperti fungsi add-in lainnya.

#### Instalasi

Add-In Excel merupakan bagian dari DWSIM Simulator untuk Desktop Windows - Anda harus menginstalnya terlebih dahulu.

Ingat lokasi tempat DWSIM diinstal, karena Anda akan menggunakan lokasi ini untuk menemukan berkas XLL Add-In.

Setelah menginstal DWSIM, buka Excel dan pergi ke File \> Options \> Add-Ins \> Manage (Excel Add-Ins) \> Go \> Browse. Informasi lebih lanjut: Add or remove add-ins in Excel

The add-in needs the 64-bit edition of Excel. Look for **DWSIM_64.xll** in DWSIM’s installation directory.

#### Penggunaan

Fungsi yang diekspos oleh add-in ini akan dikelompokkan dalam kategori bernama DWSIM:

When you type one of these functions in a cell, Excel shows the description of the function and of the argument that you are typing.




![](images/screens64/Excel03.png)



Fungsi perhitungan properti dan kesetimbangan memerlukan parameter yang harus berupa satu atau lebih nilai yang dikembalikan oleh **GetPropPackList**, **GetCompoundList**, **GetPropList**, **GetCompoundPropList** dan **GetPhaseList**. Parameter ini sudah jelas dengan sendirinya dan akan mengembalikan nilai yang tercantum dalam satu kolom, sehingga Anda mungkin perlu memilih beberapa sel dalam satu kolom dan memanggil fungsi dengan Ctrl+Shift+Enter:




![](images/screens64/Excel04.png)



Misalnya, fungsi **PTFlash** memerlukan nama Paket Properti (*Property Package*) yang digunakan, nama senyawa dan fraksi molnya, temperatur dalam K, tekanan dalam Pa, dan Anda dapat memberikan parameter interaksi baru secara opsional yang akan menimpa parameter yang digunakan secara internal oleh DWSIM. Hasil perhitungan akan dikembalikan sebagai matriks (n+2) x (4), dengan n adalah jumlah senyawa. Baris pertama berisi nama fasa (Vapor, Liquid, Liquid2 dan Solid, dengan urutan ini), baris kedua berisi fraksi mol fasa, dan baris-baris lainnya berisi fraksi mol senyawa pada fasa yang bersangkutan:




![](images/screens64/Excel05.png)



Untuk fungsi perhitungan flash PH, PS, TVF dan PVF, satu baris tambahan dikembalikan yang berisi temperatur dalam K atau tekanan dalam Pa pada kolom pertama.

#### Flash with the Properties of the Phases

The FlashProps function calculates a flash with the automatic flash algorithm, the same one that PTFlash4 uses, and it returns the properties of each phase that it finds. So you don’t need to call CalcProp for each phase with the composition of that phase.

The function takes the name of the Property Package, the flash type (PT, PH, PS, PVF or TVF), the two flash specifications, the compound names and their mole fractions. In a PT, PH, PS or PVF flash, the first specification is the pressure in Pa, and the second one is the temperature in K, the mixture mass enthalpy in kJ/kg, the mixture mass entropy in kJ/\[kg.K\] or the vapor fraction. In a TVF flash, the first specification is the temperature in K and the second one is the vapor fraction.

The next three arguments are optional. The properties argument takes a range or a list of property names, as GetPropList returns them. When you leave it empty, the function returns the density, enthalpy, entropy, Cp, Cv, viscosity, thermal conductivity, compressibility factor and molecular weight. The basis argument takes Mass or Mole, and the basis is Mass when you leave it empty. The initial estimate is the temperature that the search starts from, or the pressure in a TVF flash. The interaction parameter sets come after these arguments, as in the other flash functions.

The result is a table with a column for each phase that the flash found. Its first column names each row and gives the units of the row. The first rows hold the phase name, the phase fractions on a mole and on a mass basis, the temperature and the pressure, and each property takes one of the rows that follow. If a property has a value for each compound, as the fugacity coefficient and the activity coefficient do, it takes a row for each compound. If the package can’t calculate a property for a phase, that cell shows \#N/A and the other cells still show their values.

The enthalpy and entropy in the result are in J/kg and J/\[kg.K\], as CalcProp returns them, while the PH and PS specifications are in kJ/kg and kJ/\[kg.K\].

For example, =FlashProps("Peng-Robinson (PR)","PT",1000000,250,A1:A3,B1:B3) calculates the flash of the mixture in A1:B3 at 1000000 Pa and 250 K. In Excel 365 the table spills into the cells below and to the right of the formula. In older versions of Excel, select a range with enough cells and enter the formula with Ctrl+Shift+Enter.

#### Menimpa Parameter Interaksi (*Interaction Parameters*)

You can override the interaction parameters that a Property Package uses by giving the functions up to eight sets of parameters, ip1 to ip8. Each set is a range with a row and a column for each compound, in the order of the compound list, and the cell in row i and column j holds the parameter of compound i with compound j. An empty cell counts as zero. This feature is optional, and you should use it only when you know exactly what you are doing.

GetInteractionParameterSet returns the parameters that DWSIM’s databases hold for a pair of compounds, for each model that GetModelList returns.

The following table shows the sets that each Property Package takes. If you give a set that the package doesn’t take, the function returns a message that says which sets the package takes. In NRTL and UNIQUAC, the function reads the temperature-dependent B and C sets only when you give ip5. The other Property Packages, such as Raoult’s Law, Chao-Seader, Grayson-Streed and the steam tables, don’t take interaction parameters in the add-in.

|  |  |
|:---|:---|
| Property Package | Interaction parameter sets |
| Peng-Robinson (PR), Peng-Robinson 1978 (PR78), Soave-Redlich-Kwong (SRK), Lee-Kesler-Plöcker | ip1: kij |
| Peng-Robinson-Stryjek-Vera 2 (PRSV2-M and PRSV2-VL) | ip1: kij; ip2: kji |
| UNIFAC, UNIFAC-LL, Modified UNIFAC (Dortmund), Modified UNIFAC (NIST) | ip1: kij of the vapor phase (Peng-Robinson) |
| NRTL | ip1: kij of the vapor phase (Peng-Robinson); ip2: A12 (cal/mol); ip3: A21 (cal/mol); ip4: alpha12; ip5: B12 (cal/\[mol.K\]); ip6: B21 (cal/\[mol.K\]); ip7: C12 (cal/\[mol.K²\]); ip8: C21 (cal/\[mol.K²\]) |
| UNIQUAC | ip1: kij of the vapor phase (Peng-Robinson); ip2: A12 (cal/mol); ip3: A21 (cal/mol); ip4: B12 (cal/\[mol.K\]); ip5: B21 (cal/\[mol.K\]); ip6: C12 (cal/\[mol.K²\]); ip7: C21 (cal/\[mol.K²\]) |
| Wilson | ip1: kij of the vapor phase (Peng-Robinson); ip2: A12 (cal/mol); ip3: A21 (cal/mol) |

Interaction parameter sets that each Property Package takes in the Excel add-in.

