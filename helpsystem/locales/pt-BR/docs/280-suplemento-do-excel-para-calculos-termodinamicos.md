# Suplemento do Excel para cálculos termodinâmicos

#### Introdução

O suplemento DWSIM para Excel expõe ao Microsoft Excel algumas das rotinas internas de cálculo de propriedades termodinâmicas, incluindo:

- Propriedades de componentes puros (por exemplo, ponto de ebulição, capacidade calorífica, viscosidade...)

- Propriedades de misturas monofásicas (por exemplo, entalpia, entropia, massa molar, condutividade térmica, viscosidade...)

- Calculadoras de flash pressão-temperatura, pressão-entalpia, pressão-entropia, pressão-fração de vapor e temperatura-fração de vapor, com um algoritmo à sua escolha

- A flash that returns the properties of each phase that it finds (FlashProps)

- Outras funções auxiliares

As funcionalidades de cálculo de propriedades e de equilíbrio passam a estar disponíveis no Excel como qualquer outra função de suplemento.

#### Instalação

O suplemento do Excel faz parte do DWSIM Simulator para Windows Desktop - você precisa instalá-lo primeiro.

Lembre-se do local onde o DWSIM foi instalado, porque você vai usar esse local para encontrar o arquivo XLL do suplemento.

Depois de instalar o DWSIM, abra o Excel e vá em Arquivo \> Opções \> Suplementos \> Gerenciar (Suplementos do Excel) \> Ir \> Procurar (*File \> Options \> Add-Ins \> Manage (Excel Add-Ins) \> Go \> Browse*). Mais informações: Adicionar ou remover suplementos no Excel

The add-in needs the 64-bit edition of Excel. Look for **DWSIM_64.xll** in DWSIM’s installation directory.

#### Uso

As funções expostas por este suplemento ficam agrupadas em uma categoria chamada DWSIM:

When you type one of these functions in a cell, Excel shows the description of the function and of the argument that you are typing.




![](images/screens64/Excel03.png)



As funções de cálculo de propriedades e de equilíbrio exigem parâmetros que devem ser um ou mais valores retornados por **GetPropPackList**, **GetCompoundList**, **GetPropList**, **GetCompoundPropList** e **GetPhaseList**. Essas funções são autoexplicativas e retornam valores listados em uma única coluna, então provavelmente você terá de selecionar algumas células em uma única coluna e chamar as funções com Ctrl+Shift+Enter:




![](images/screens64/Excel04.png)



Por exemplo, a função **PTFlash** exige o nome do pacote de propriedades a ser usado, os nomes dos componentes e as frações molares, a temperatura em K, a pressão em Pa e, opcionalmente, novos parâmetros de interação que substituirão os usados internamente pelo DWSIM. Os resultados do cálculo são retornados como uma matriz (n+2) x (4), onde n é o número de componentes. A primeira linha contém os nomes das fases (Vapor, Liquid, Liquid2 e Solid, nessa ordem), a segunda contém as frações molares das fases e as demais linhas contêm as frações molares dos componentes nas fases correspondentes:




![](images/screens64/Excel05.png)



Nas funções de cálculo de flash PH, PS, TVF e PVF, é retornada uma linha adicional que contém a temperatura em K ou a pressão em Pa na primeira coluna.

#### Flash with the Properties of the Phases

The FlashProps function calculates a flash with the automatic flash algorithm, the same one that PTFlash4 uses, and it returns the properties of each phase that it finds. So you don’t need to call CalcProp for each phase with the composition of that phase.

The function takes the name of the Property Package, the flash type (PT, PH, PS, PVF or TVF), the two flash specifications, the compound names and their mole fractions. In a PT, PH, PS or PVF flash, the first specification is the pressure in Pa, and the second one is the temperature in K, the mixture mass enthalpy in kJ/kg, the mixture mass entropy in kJ/\[kg.K\] or the vapor fraction. In a TVF flash, the first specification is the temperature in K and the second one is the vapor fraction.

The next three arguments are optional. The properties argument takes a range or a list of property names, as GetPropList returns them. When you leave it empty, the function returns the density, enthalpy, entropy, Cp, Cv, viscosity, thermal conductivity, compressibility factor and molecular weight. The basis argument takes Mass or Mole, and the basis is Mass when you leave it empty. The initial estimate is the temperature that the search starts from, or the pressure in a TVF flash. The interaction parameter sets come after these arguments, as in the other flash functions.

The result is a table with a column for each phase that the flash found. Its first column names each row and gives the units of the row. The first rows hold the phase name, the phase fractions on a mole and on a mass basis, the temperature and the pressure, and each property takes one of the rows that follow. If a property has a value for each compound, as the fugacity coefficient and the activity coefficient do, it takes a row for each compound. If the package can’t calculate a property for a phase, that cell shows \#N/A and the other cells still show their values.

The enthalpy and entropy in the result are in J/kg and J/\[kg.K\], as CalcProp returns them, while the PH and PS specifications are in kJ/kg and kJ/\[kg.K\].

For example, =FlashProps("Peng-Robinson (PR)","PT",1000000,250,A1:A3,B1:B3) calculates the flash of the mixture in A1:B3 at 1000000 Pa and 250 K. In Excel 365 the table spills into the cells below and to the right of the formula. In older versions of Excel, select a range with enough cells and enter the formula with Ctrl+Shift+Enter.

#### Substituição dos parâmetros de interação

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

