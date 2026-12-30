# Complemento de Excel para cálculos termodinámicos

#### Introducción

El complemento de Excel de DWSIM expone a Microsoft Excel algunas de las rutinas internas de cálculo de propiedades termodinámicas, entre ellas:

- Propiedades de compuestos individuales (por ejemplo, punto de ebullición, capacidad calorífica, viscosidad...)

- Propiedades de mezclas monofásicas (por ejemplo, entalpía, entropía, masa molar, conductividad térmica, viscosidad...)

- Calculadoras de flash presión-temperatura, presión-entalpía, presión-entropía, presión-fracción de vapor y temperatura-fracción de vapor, con el algoritmo que usted elija

- A flash that returns the properties of each phase that it finds (FlashProps)

- Otras funciones auxiliares

La funcionalidad de cálculo de propiedades y de equilibrio está ahora disponible en Excel como cualquier otra función de complemento.

#### Instalación

El complemento de Excel forma parte de DWSIM Simulator para escritorio de Windows - debe instalarlo primero.

Recuerde la ubicación donde se instaló DWSIM, porque usará esa ubicación para encontrar el archivo XLL del complemento.

Después de instalar DWSIM, abra Excel y vaya a Archivo \> Opciones \> Complementos \> Administrar (Complementos de Excel) \> Ir \> Examinar (*File \> Options \> Add-Ins \> Manage (Excel Add-Ins) \> Go \> Browse*). Más información: Agregar o quitar complementos en Excel

The add-in needs the 64-bit edition of Excel. Look for **DWSIM_64.xll** in DWSIM’s installation directory.

#### Uso

Las funciones que expone este complemento se agrupan en una categoría llamada DWSIM:

When you type one of these functions in a cell, Excel shows the description of the function and of the argument that you are typing.




![](images/screens64/Excel03.png)



Las funciones de cálculo de propiedades y de equilibrio requieren parámetros que deben ser uno o más valores devueltos por **GetPropPackList**, **GetCompoundList**, **GetPropList**, **GetCompoundPropList** y **GetPhaseList**. Estas funciones se explican por sí mismas y devuelven los valores en una sola columna, por lo que probablemente tendrá que seleccionar algunas celdas de una sola columna y llamar a las funciones con Ctrl+Shift+Enter:




![](images/screens64/Excel04.png)



Por ejemplo, la función **PTFlash** requiere el nombre del paquete de propiedades que se usará, los nombres de los compuestos y las fracciones molares, la temperatura en K y la presión en Pa, y usted puede proporcionar opcionalmente nuevos parámetros de interacción que sustituirán a los que DWSIM usa internamente. Los resultados del cálculo se devuelven como una matriz de (n+2) x (4), donde n es el número de compuestos. La primera fila contiene los nombres de las fases (Vapor, Liquid, Liquid2 y Solid, en este orden), la segunda contiene las fracciones molares de las fases y las demás líneas contienen las fracciones molares de los compuestos en las fases correspondientes:




![](images/screens64/Excel05.png)



Para las funciones de cálculo de flash PH, PS, TVF y PVF, se devuelve una línea adicional que contiene la temperatura en K o la presión en Pa en la primera columna.

#### Flash with the Properties of the Phases

The FlashProps function calculates a flash with the automatic flash algorithm, the same one that PTFlash4 uses, and it returns the properties of each phase that it finds. So you don’t need to call CalcProp for each phase with the composition of that phase.

The function takes the name of the Property Package, the flash type (PT, PH, PS, PVF or TVF), the two flash specifications, the compound names and their mole fractions. In a PT, PH, PS or PVF flash, the first specification is the pressure in Pa, and the second one is the temperature in K, the mixture mass enthalpy in kJ/kg, the mixture mass entropy in kJ/\[kg.K\] or the vapor fraction. In a TVF flash, the first specification is the temperature in K and the second one is the vapor fraction.

The next three arguments are optional. The properties argument takes a range or a list of property names, as GetPropList returns them. When you leave it empty, the function returns the density, enthalpy, entropy, Cp, Cv, viscosity, thermal conductivity, compressibility factor and molecular weight. The basis argument takes Mass or Mole, and the basis is Mass when you leave it empty. The initial estimate is the temperature that the search starts from, or the pressure in a TVF flash. The interaction parameter sets come after these arguments, as in the other flash functions.

The result is a table with a column for each phase that the flash found. Its first column names each row and gives the units of the row. The first rows hold the phase name, the phase fractions on a mole and on a mass basis, the temperature and the pressure, and each property takes one of the rows that follow. If a property has a value for each compound, as the fugacity coefficient and the activity coefficient do, it takes a row for each compound. If the package can’t calculate a property for a phase, that cell shows \#N/A and the other cells still show their values.

The enthalpy and entropy in the result are in J/kg and J/\[kg.K\], as CalcProp returns them, while the PH and PS specifications are in kJ/kg and kJ/\[kg.K\].

For example, =FlashProps("Peng-Robinson (PR)","PT",1000000,250,A1:A3,B1:B3) calculates the flash of the mixture in A1:B3 at 1000000 Pa and 250 K. In Excel 365 the table spills into the cells below and to the right of the formula. In older versions of Excel, select a range with enough cells and enter the formula with Ctrl+Shift+Enter.

#### Sustitución de los parámetros de interacción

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

