# 用於熱力學計算的 Excel 載入項

#### 簡介

DWSIM Excel 載入項將部分內部熱力學性質計算例程公開給 Microsoft Excel，包括：

- 單一化合物性質（例如沸點、熱容、黏度……）

- 單相混合物性質（例如焓、熵、摩爾質量、熱導率、黏度……）

- 壓力-溫度、壓力-焓、壓力-熵、壓力-汽化分率和溫度-汽化分率閃蒸計算器，可使用自選的演算法

- A flash that returns the properties of each phase that it finds (FlashProps)

- 其他輔助函數

性質和平衡計算功能現在可以像其他任何載入項函數一樣在 Excel 中使用。

#### 安裝

Excel 載入項是 DWSIM Simulator for Windows Desktop 的一部分，必須先安裝 DWSIM。

記住 DWSIM 的安裝位置，因為需要在該位置找到載入項的 XLL 檔案。

安裝 DWSIM 後，開啟 Excel，依次進入 File \> Options \> Add-Ins \> Manage (Excel Add-Ins) \> Go \> Browse。更多資訊：Add or remove add-ins in Excel

The add-in needs the 64-bit edition of Excel. Look for **DWSIM_64.xll** in DWSIM’s installation directory.

#### 用法

該載入項公開的函數歸入名為 DWSIM 的類別中：

When you type one of these functions in a cell, Excel shows the description of the function and of the argument that you are typing.




![](images/screens64/Excel03.png)



性質和平衡計算函數所需的參數必須是 **GetPropPackList**、**GetCompoundList**、**GetPropList**、**GetCompoundPropList** 和 **GetPhaseList** 返回的一個或多個值。這些函數的含義一目瞭然，它們返回的值列在單獨一列中，因此可能需要在一列中選擇若干單元格，並使用 Ctrl+Shift+Enter 呼叫這些函數：




![](images/screens64/Excel04.png)



例如，**PTFlash** 函數需要所用物性包（*Property Package*）的名稱、組分名稱和摩爾分數、以 K 為單位的溫度、以 Pa 為單位的壓力，還可以選擇提供新的交互參數，以覆蓋 DWSIM 內部使用的參數。計算結果以 (n+2) x (4) 矩陣的形式返回，其中 n 為組分數。第一行包含相的名稱（依次為 Vapor、Liquid、Liquid2 和 Solid），第二行包含各相的摩爾分數，其餘各行包含各組分在相應相中的摩爾分數：




![](images/screens64/Excel05.png)



對於 PH、PS、TVF 和 PVF 閃蒸計算函數，會多返回一行，其第一列包含以 K 為單位的溫度或以 Pa 為單位的壓力。

#### Flash with the Properties of the Phases

The FlashProps function calculates a flash with the automatic flash algorithm, the same one that PTFlash4 uses, and it returns the properties of each phase that it finds. So you don’t need to call CalcProp for each phase with the composition of that phase.

The function takes the name of the Property Package, the flash type (PT, PH, PS, PVF or TVF), the two flash specifications, the compound names and their mole fractions. In a PT, PH, PS or PVF flash, the first specification is the pressure in Pa, and the second one is the temperature in K, the mixture mass enthalpy in kJ/kg, the mixture mass entropy in kJ/\[kg.K\] or the vapor fraction. In a TVF flash, the first specification is the temperature in K and the second one is the vapor fraction.

The next three arguments are optional. The properties argument takes a range or a list of property names, as GetPropList returns them. When you leave it empty, the function returns the density, enthalpy, entropy, Cp, Cv, viscosity, thermal conductivity, compressibility factor and molecular weight. The basis argument takes Mass or Mole, and the basis is Mass when you leave it empty. The initial estimate is the temperature that the search starts from, or the pressure in a TVF flash. The interaction parameter sets come after these arguments, as in the other flash functions.

The result is a table with a column for each phase that the flash found. Its first column names each row and gives the units of the row. The first rows hold the phase name, the phase fractions on a mole and on a mass basis, the temperature and the pressure, and each property takes one of the rows that follow. If a property has a value for each compound, as the fugacity coefficient and the activity coefficient do, it takes a row for each compound. If the package can’t calculate a property for a phase, that cell shows \#N/A and the other cells still show their values.

The enthalpy and entropy in the result are in J/kg and J/\[kg.K\], as CalcProp returns them, while the PH and PS specifications are in kJ/kg and kJ/\[kg.K\].

For example, =FlashProps("Peng-Robinson (PR)","PT",1000000,250,A1:A3,B1:B3) calculates the flash of the mixture in A1:B3 at 1000000 Pa and 250 K. In Excel 365 the table spills into the cells below and to the right of the formula. In older versions of Excel, select a range with enough cells and enter the formula with Ctrl+Shift+Enter.

#### 覆蓋交互參數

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

