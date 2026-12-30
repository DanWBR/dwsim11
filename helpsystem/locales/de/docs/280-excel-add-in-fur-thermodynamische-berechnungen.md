# Excel-Add-In für thermodynamische Berechnungen

#### Einführung

Das DWSIM-Excel-Add-In stellt Microsoft Excel einige der internen Routinen zur Berechnung thermodynamischer Eigenschaften zur Verfügung, darunter:

- Eigenschaften einzelner Komponenten (z. B. Siedepunkt, Wärmekapazität, Viskosität ...)

- Eigenschaften von Gemischen in einer Phase (z. B. Enthalpie, Entropie, molare Masse, Wärmeleitfähigkeit, Viskosität ...)

- Flash-Rechner für Druck-Temperatur, Druck-Enthalpie, Druck-Entropie, Druck-Dampfanteil und Temperatur-Dampfanteil mit einem Algorithmus Ihrer Wahl

- A flash that returns the properties of each phase that it finds (FlashProps)

- Weitere Hilfsfunktionen

Die Berechnung von Eigenschaften und Gleichgewichten steht Excel jetzt wie jede andere Add-In-Funktion zur Verfügung.

#### Installation

Das Excel-Add-In ist Teil des DWSIM Simulator für Windows Desktop. Sie müssen diesen zuerst installieren.

Merken Sie sich den Ort, an dem DWSIM installiert wurde, denn Sie benötigen ihn, um die XLL-Datei des Add-Ins zu finden.

Öffnen Sie nach der Installation von DWSIM Excel und gehen Sie zu Datei \> Optionen \> Add-Ins \> Verwalten (Excel-Add-Ins) \> Gehe zu \> Durchsuchen. Weitere Informationen: Hinzufügen oder Entfernen von Add-Ins in Excel

The add-in needs the 64-bit edition of Excel. Look for **DWSIM_64.xll** in DWSIM’s installation directory.

#### Verwendung

Die von diesem Add-In bereitgestellten Funktionen werden in einer Kategorie mit dem Namen DWSIM zusammengefasst:

When you type one of these functions in a cell, Excel shows the description of the function and of the argument that you are typing.




![](images/screens64/Excel03.png)



Die Funktionen zur Berechnung von Eigenschaften und Gleichgewichten benötigen Parameter, die einer oder mehreren Rückgaben von **GetPropPackList**, **GetCompoundList**, **GetPropList**, **GetCompoundPropList** und **GetPhaseList** entsprechen müssen. Die Funktionen sind selbsterklärend und geben Werte zurück, die in einer einzigen Spalte aufgelistet sind. Wahrscheinlich müssen Sie daher einige Zellen in einer einzigen Spalte markieren und die Funktionen mit Strg+Umschalt+Eingabe aufrufen:




![](images/screens64/Excel04.png)



Die Funktion **PTFlash** benötigt zum Beispiel den Namen des zu verwendenden Stoffdatenpakets, die Namen und Stoffmengenanteile der Komponenten, die Temperatur in K und den Druck in Pa. Optional können Sie neue Wechselwirkungsparameter angeben, welche die intern von DWSIM verwendeten überschreiben. Die Berechnungsergebnisse werden als (n+2) x (4)-Matrix zurückgegeben, wobei n die Anzahl der Komponenten ist. Die erste Zeile enthält die Namen der Phasen (in dieser Reihenfolge Vapor, Liquid, Liquid2 und Solid), die zweite die Stoffmengenanteile der Phasen, und die übrigen Zeilen enthalten die Stoffmengenanteile der Komponenten in den jeweiligen Phasen:




![](images/screens64/Excel05.png)



Bei den Flash-Berechnungsfunktionen PH, PS, TVF und PVF wird eine zusätzliche Zeile zurückgegeben, die in der ersten Spalte die Temperatur in K oder den Druck in Pa enthält.

#### Flash with the Properties of the Phases

The FlashProps function calculates a flash with the automatic flash algorithm, the same one that PTFlash4 uses, and it returns the properties of each phase that it finds. So you don’t need to call CalcProp for each phase with the composition of that phase.

The function takes the name of the Property Package, the flash type (PT, PH, PS, PVF or TVF), the two flash specifications, the compound names and their mole fractions. In a PT, PH, PS or PVF flash, the first specification is the pressure in Pa, and the second one is the temperature in K, the mixture mass enthalpy in kJ/kg, the mixture mass entropy in kJ/\[kg.K\] or the vapor fraction. In a TVF flash, the first specification is the temperature in K and the second one is the vapor fraction.

The next three arguments are optional. The properties argument takes a range or a list of property names, as GetPropList returns them. When you leave it empty, the function returns the density, enthalpy, entropy, Cp, Cv, viscosity, thermal conductivity, compressibility factor and molecular weight. The basis argument takes Mass or Mole, and the basis is Mass when you leave it empty. The initial estimate is the temperature that the search starts from, or the pressure in a TVF flash. The interaction parameter sets come after these arguments, as in the other flash functions.

The result is a table with a column for each phase that the flash found. Its first column names each row and gives the units of the row. The first rows hold the phase name, the phase fractions on a mole and on a mass basis, the temperature and the pressure, and each property takes one of the rows that follow. If a property has a value for each compound, as the fugacity coefficient and the activity coefficient do, it takes a row for each compound. If the package can’t calculate a property for a phase, that cell shows \#N/A and the other cells still show their values.

The enthalpy and entropy in the result are in J/kg and J/\[kg.K\], as CalcProp returns them, while the PH and PS specifications are in kJ/kg and kJ/\[kg.K\].

For example, =FlashProps("Peng-Robinson (PR)","PT",1000000,250,A1:A3,B1:B3) calculates the flash of the mixture in A1:B3 at 1000000 Pa and 250 K. In Excel 365 the table spills into the cells below and to the right of the formula. In older versions of Excel, select a range with enough cells and enter the formula with Ctrl+Shift+Enter.

#### Überschreiben von Wechselwirkungsparametern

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

