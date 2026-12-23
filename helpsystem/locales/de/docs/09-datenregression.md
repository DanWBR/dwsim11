# Datenregression

Der Assistent Datenregression (*Data Regression*) passt die binären Wechselwirkungsparameter eines Stoffdatenpakets an gemessene Phasengleichgewichtsdaten eines Komponentenpaars an. Öffnen Sie ihn in der klassischen Oberfläche mit **Datei \> Neue Datenregressionsstudie** (*File \> New Data Regression Study*) oder mit der Karte **Datenregression** des Startbildschirms und in der plattformübergreifenden Oberfläche mit **Extras \> Datenregression** (*Tools \> Data Regression*). Er öffnet sich auch, wenn Sie eine Regressionsfalldatei (.dwrsd) öffnen, und von den Wechselwirkungsparametern eines NRTL- oder UNIQUAC-Stoffdatenpakets aus: in der plattformübergreifenden Oberfläche mit der Schaltfläche **Regressieren** (*Regress*) neben einem Paar und in der klassischen Oberfläche mit **Regress this binary** im Kontextmenü eines Paars.

Der Assistent passt die Parameter der folgenden Modelle an:

- NRTL (A12 und A21 in cal/mol und der Nicht-Zufälligkeitsparameter alpha12), UNIQUAC und Wilson (A12 und A21 in cal/mol);

- Peng-Robinson, Soave-Redlich-Kwong und Lee-Kesler-Plöcker (kij);

- Peng-Robinson-Stryjek-Vera 2 in der Margules-Form (PRSV2-M) und in der van-Laar-Form (PRSV2-VL) (kij und kji).

Er verarbeitet die folgenden Arten von Daten:

- Dampf-Flüssig-Gleichgewicht bei konstantem Druck (T-x-y), bei konstanter Temperatur (P-x-y) oder mit T und P, die an jedem Punkt gemessen wurden (T-P-x-y);

- Flüssig-Flüssig-Gleichgewicht bei konstantem Druck (T-x-x), bei konstanter Temperatur (P-x-x) oder mit T und P, die an jedem Punkt gemessen wurden (T-P-x-x);

- Fest-Flüssig-Gleichgewicht von Gemischen mit einem Eutektikum und von Mischkristallen (Liquidus- und Solidustemperaturen).

Der Assistent hat acht Schritte, die auf seiner linken Seite aufgeführt sind. Sobald Sie einen Schritt gesehen haben, können Sie mit einem Klick auf seinen Namen zu ihm zurückkehren. Außerhalb des Assistenten ändert sich nichts, bis Sie im letzten Schritt auf **Fertig stellen** (*Finish*) klicken, sodass Sie die Regression ausführen, die Ergebnisse ansehen, zu den Daten oder zum Modell zurückkehren und sie so oft wie nötig erneut ausführen können.

#### Ausgangspunkt



<a id="fig:regression-start"></a>
![<span id="fig:regression-start" data-label="fig:regression-start"></span>Der Ausgangspunkt des Assistenten Datenregression (<em>Data Regression</em>).](images/screens_regression/step1.png)

*Abbildung 1: <span id="fig:regression-start" data-label="fig:regression-start"></span>Der Ausgangspunkt des Assistenten Datenregression (<em>Data Regression</em>).*



Wählen Sie **Neue Regression** (*New Regression*), um mit einer leeren Tabelle zu beginnen, **Gespeicherten Fall öffnen** (*Open a Saved Case*), um eine Regression fortzusetzen, die Sie zuvor gespeichert haben, oder **Beispiel öffnen** (*Open an Example*), um eines der Beispiele zu laden, die mit DWSIM geliefert werden. Die Beispiele umfassen VLE-, LLE- und SLE-Daten mit Aktivitätsmodellen und Zustandsgleichungen.

Der Assistent speichert Fälle als Textdateien im JSON-Format mit der Erweiterung .dwrsd. Er öffnet auch die binären .dwrsd-Dateien von DWSIM 2 bis 10 und die .dwrsd2-Dateien früherer Versionen von DWSIM 11.

#### Komponenten



<a id="fig:regression-compounds"></a>
![<span id="fig:regression-compounds" data-label="fig:regression-compounds"></span>Die Komponenten der Daten und die Art des Gleichgewichts.](images/screens_regression/step2.png)

*Abbildung 2: <span id="fig:regression-compounds" data-label="fig:regression-compounds"></span>Die Komponenten der Daten und die Art des Gleichgewichts.*



Geben Sie einen Titel für die Regression ein und wählen Sie die erste und die zweite Komponente in den beiden Listen aus. Sie können eine Liste nach Name, CAS-Nummer oder Summenformel durchsuchen. Die Stoffmengenanteile der Daten (x1 und y1) sind die der ersten Komponente, und A12 ist der Parameter der ersten Komponente in der zweiten.

Wählen Sie dann die Art des Gleichgewichts (VLE, LLE, SLE oder Mischkristall) und das, was die Daten konstant halten: den Druck, die Temperatur oder keines von beiden, wenn beide an jedem Punkt gemessen werden.

#### Experimentelle Daten



<a id="fig:regression-data"></a>
![<span id="fig:regression-data" data-label="fig:regression-data"></span>Die experimentellen Daten der Regression.](images/screens_regression/step3.png)

*Abbildung 3: <span id="fig:regression-data" data-label="fig:regression-data"></span>Die experimentellen Daten der Regression.*



Wenn die Daten den Druck oder die Temperatur konstant halten, geben Sie diesen Wert in einer beliebigen Einheit in das Feld oben ein. Die Tabelle hat eine Zeile je Punkt und eine Spalte je Messwert. Wählen Sie die Einheiten der Temperaturen und der Drücke der Tabelle in den Listen darüber aus. Wenn Sie das Häkchen eines Punkts in der Spalte **Verwenden** (*Use*) entfernen, lässt die Regression ihn aus, und der Punkt bleibt in der Tabelle.

Es gibt fünf Möglichkeiten, die Tabelle zu füllen:

- **Punkte eingeben:** Klicken Sie auf **Zeile hinzufügen** (*Add Row*) und geben Sie die Werte jedes Punkts ein.

- **Aus einer Tabellenkalkulation einfügen:** Kopieren Sie einen Zellblock in einer Tabellenkalkulation, klicken Sie auf die erste Zelle der Tabelle und drücken Sie Strg+V. Der Block füllt die Tabelle ab dieser Zelle, und die Tabelle erhält neue Zeilen, wenn der Block über die letzte Zeile hinausgeht. **Aus der Zwischenablage einfügen** (*Paste From the Clipboard*) macht dasselbe mit der ganzen Tabelle.

- **Import a file:** pick an XLSX workbook (the wizard reads its first sheet) or a CSV, TSV or TXT file in **Import the points from a file**. When the first row has titles such as T, P, x1, y1 (x1 and x2 for LLE, x1, Liquidus T and Solidus T for SLE, T, g1 and g2 for activity coefficients at infinite dilution), the wizard places each column by its title, and it reads the unit of a title such as `T (K)` or `P / kPa`. When the file doesn’t have titles, the columns go in the order of the table. With **An import replaces the points of the table** ticked, the import takes the place of the points that the table had.

- **KDB durchsuchen (*Search the KDB*):** lädt VLE-Daten des Paars aus der Korean Thermophysical Properties Data Bank herunter.

- **Lokale Datenbank durchsuchen (*Search the Local Database*):** durchsucht die lokale Datenbank für Phasengleichgewichte, die Abschnitt [Suche nach binären Phasengleichgewichtsdaten](#sub:regression-thermoml) beschreibt.

Wenn ein VLE-Punkt eine Zusammensetzung und eine Temperatur oder einen Druck hat, berechnet **Fehlende Werte berechnen** (*Calculate the Missing Values*) die leeren Werte des Punkts (T, P, x1 oder y1) mit einem Modell und den Parametern aus dessen Datenbank: den Siedepunkt aus einer Flüssigkeitszusammensetzung oder den Taupunkt aus einer Dampfzusammensetzung.

Unter der Tabelle prüft der Assistent die Daten während der Eingabe: Er weist auf Stoffmengenanteile außerhalb von 0 bis 1 hin, auf leere Werte, die die Daten benötigen, auf Punkte, die einen früheren Punkt wiederholen, und auf eine Tabelle mit weniger Punkten, als das Modell Parameter hat. Das Diagramm zeigt die Punkte.

Bei T-x-y- und P-x-y-Daten führt der Assistent außerdem den Flächentest nach Herington durch. Er berechnet die Aktivitätskoeffizienten aus den Daten mit einem idealen Dampf und den Dampfdrücken der Komponenten und vergleicht die Flächen von $\ln(\gamma_{1}/\gamma_{2})$ oberhalb und unterhalb von null als Funktion von $x_{1}$ . D ist die Nettofläche bezogen auf die Gesamtfläche, in Prozent. Isobare Daten bestehen den Test, wenn $D-J<10$ gilt, wobei $J=150\,(T_{max}-T_{min})/T_{min}$ , und isotherme Daten bestehen ihn, wenn $D<10$ gilt. Die Daten decken x1 selten von 0 bis 1 ab, daher sollten Sie den Test als Orientierung betrachten. Wenn die Daten ihn nicht bestehen, prüfen Sie die Dampfzusammensetzungen oder passen Sie nur die Temperaturen oder die Drücke an.

The regression can fit more than one table at once. **Add a Data Set** adds a table of another kind: T-x-y, P-x-y or T-P-x-y VLE, LLE, activity coefficients at infinite dilution, or azeotropes. Each set has its own table, its own constant temperature or pressure, and its own weight, and **Data set in the table** picks the set that the table shows. **Remove This Data Set** deletes the set in the table. The main data, whose kind the Compounds step picks, always stays.

- **Activity coefficients at infinite dilution:** each point has the temperature and the activity coefficient at infinite dilution of the first compound in the second (g1), of the second in the first (g2), or both. The model calculates them at a mole fraction of 1E-8, and they need an activity model (NRTL, UNIQUAC or Wilson).

- **Azeotropes:** each point has the temperature, the pressure and the mole fraction of the first compound in the azeotrope. The model calculates the bubble point of that liquid at that pressure, and the regression compares the bubble temperature with the measured one and the composition of the vapor with that of the liquid, since both are the same at an azeotrope.

With more than one data set, the objective adds the mean of the squared deviations of each set times its weight. So that sets of different kinds can be added, the deviations of temperatures and pressures are divided by the measured values, those of mole fractions are taken as they are, and those of activity coefficients are taken on a log scale, all in percent. A weight of 0 leaves a set out of the fit, and the results still show how the model predicts it.

#### Modell



<a id="fig:regression-model"></a>
![<span id="fig:regression-model" data-label="fig:regression-model"></span>Das Modell und seine Parameter.](images/screens_regression/step4.png)

*Abbildung 4: <span id="fig:regression-model" data-label="fig:regression-model"></span>Das Modell und seine Parameter.*



Der Assistent empfiehlt bis zu drei Modelle für die Komponenten und die Daten: Aktivitätsmodelle (NRTL, UNIQUAC, Wilson) für VLE polarer Komponenten bei niedrigem Druck, für LLE und für SLE, und Zustandsgleichungen für Kohlenwasserstoffe, Gase und Drücke über 10 bar. Lee-Kesler-Plöcker steht an erster Stelle, wenn ein leichtes Gas wie Wasserstoff auf eine schwerere Komponente trifft. Sie können jedes andere Modell der Liste wählen. Das Wilson-Modell kann keine zwei flüssigen Phasen beschreiben, daher bietet der Assistent es für LLE-Daten nicht an.

Die Parametertabelle enthält den Anfangswert und die Grenzen jedes Parameters. Setzen Sie ein Häkchen bei **Fest** (*Fixed*), um einen Parameter auf seinem Anfangswert zu halten, zum Beispiel alpha12 von NRTL auf 0.3. Ein guter Anfangswert ist wichtig, weil zwei verschiedene Parametersätze einige wenige Punkte gleich gut beschreiben können. Die Schaltflächen unter der Tabelle helfen dabei:

- **Mit UNIFAC abschätzen (*Estimate With UNIFAC*)** und **Mit Modified UNIFAC (Dortmund) abschätzen (*Estimate With Modified UNIFAC (Dortmund)*):** passen die Parameter des Aktivitätsmodells an die Aktivitätskoeffizienten an, die UNIFAC aus der Struktur der Komponenten vorhersagt.

- **Werte der Datenbank verwenden (*Use the Databank Values*):** übernimmt die Parameter, die die Datenbank von DWSIM für das Paar hat, sofern sie welche hat.

- **Parameter zurücksetzen (*Reset the Parameters*):** kehrt zu den Standardwerten und Grenzen des Modells zurück.

With **Ideal vapor** ticked, the fugacity coefficients of the vapor are 1 and all the non-ideality sits in the liquid; unticked, Peng-Robinson calculates the vapor. Use the parameters in the simulation with the same choice. For UNIQUAC and NRTL and data at more than one temperature, **Temperature dependence of A12 and A21** fits A12 and A21 as $A+B\,T$ or $A+B\,T+C\,T^{2}$ , with T in K, to all the points of all the data sets at once, and alpha12 stays constant. When the data are a single table, the wizard first fits the parameters at each temperature and passes a line or a parabola through them, and the fit of all the points starts from there. When there are several data sets, $A+B\,T+C\,T^{2}$ starts from $A+B\,T$ . The result has A, B and C of both parameters. If parameters fitted to activity coefficients at infinite dilution predict two liquids where the data don’t have them, a free alpha12 may help.

#### Regressionsoptionen



<a id="fig:regression-options"></a>
![<span id="fig:regression-options" data-label="fig:regression-options"></span>Die Optionen der Regression.](images/screens_regression/step5.png)

*Abbildung 5: <span id="fig:regression-options" data-label="fig:regression-options"></span>Die Optionen der Regression.*



The regression minimizes the sum of the squared deviations between the values that the model calculates and the measured ones. For VLE data, it can minimize the deviations of the bubble temperature or pressure and of the vapor mole fraction (recommended), of the temperature or pressure only, or of the vapor composition only. For LLE data, it minimizes the deviations of the compositions of both liquids, and for SLE data, those of the liquidus and solidus temperatures. With **Relative deviations** ticked, each deviation is divided by the measured value, so that small values weigh as much as large ones. With more than one data set, the wizard doesn’t show **Relative deviations**, because the deviations of temperatures and pressures are always relative then.

Die Standardeinstellungen passen für die meisten Daten: IPOPT als Optimierer, eine Toleranz von 1E-5 und 250 Iterationen. Wenn IPOPT sich nicht von den Anfangswerten wegbewegt, fährt der Assistent von dort aus mit Limited Memory BFGS fort und meldet dies in den Ergebnissen. Die Liste der Optimierer enthält außerdem Truncated Newton, Nelder-Mead Simplex Downhill und die stochastischen Verfahren der Bibliothek SwarmOps.

#### Ausführen



<a id="fig:regression-run"></a>
![<span id="fig:regression-run" data-label="fig:regression-run"></span>Die Ausführung der Regression mit der Zielfunktion bei jeder Auswertung.](images/screens_regression/step6.png)

*Abbildung 6: <span id="fig:regression-run" data-label="fig:regression-run"></span>Die Ausführung der Regression mit der Zielfunktion bei jeder Auswertung.*



Klicken Sie auf **Regression ausführen** (*Run the Regression*). Während sie läuft, verfolgt das Diagramm die Zielfunktion bei jeder Auswertung und den bisher besten Wert, und das Protokoll listet die Parameter jeder Auswertung auf. Sie können jederzeit auf **Abbrechen** (*Cancel*) klicken; der Assistent behält die besten Parameter, die er bis dahin gefunden hat. **Mit den Anfangswerten berechnen** (*Calculate With the Initial Values*) berechnet die Punkte einmal mit den Anfangswerten, ohne den Optimierer, damit Sie sehen können, wie weit das Modell zu Beginn von den Daten entfernt ist.

Wenn Sie nach einer Ausführung die Daten, das Modell oder die Optionen ändern, fordert der Assistent Sie auf, die Regression erneut auszuführen, bevor Sie fortfahren.

#### Ergebnisse



<a id="fig:regression-results"></a>
![<span id="fig:regression-results" data-label="fig:regression-results"></span>Die Ergebnisse: die Parameter, die Abweichungen und das Phasendiagramm.](images/screens_regression/step7.png)

*Abbildung 7: <span id="fig:regression-results" data-label="fig:regression-results"></span>Die Ergebnisse: die Parameter, die Abweichungen und das Phasendiagramm.*



Die Zusammenfassung listet die Parameter auf und für jede Messgröße die mittlere absolute Abweichung (AAD), die mittlere absolute relative Abweichung (AARD, in Prozent, mit den Temperaturen in K) und die größte Abweichung mit ihrem Punkt. Sie warnt außerdem, wenn ein Parameter an einer seiner Grenzen geendet hat, wenn der Optimierer alle seine Iterationen verbraucht hat, wenn das Modell einige Punkte nicht berechnen konnte und wenn eine Abweichung groß ist.

With more than one data set, the summary lists the deviations of each set, and **Data set** picks the set that the chart and the table show. For activity coefficients at infinite dilution, the chart shows them against the temperature. For azeotropes, it shows the measured temperatures and the bubble temperatures that the model calculates at the composition and the pressure of each azeotrope.

Das Diagramm zeigt das Phasendiagramm mit den Messpunkten und den Kurven des Modells, die Werte, die das Modell berechnet, gegenüber den gemessenen oder die relative Abweichung jedes Punkts. Bei T-x-y-, P-x-y- und SLE-Daten decken die Kurven des Phasendiagramms den gesamten Zusammensetzungsbereich ab. Die Tabelle unter dem Diagramm listet die gemessenen und die berechneten Werte jedes Punkts auf.

Um die Anpassung zu verbessern, kehren Sie mit den Schritten auf der linken Seite zu den Daten, dem Modell oder den Optionen zurück und führen Sie die Regression erneut aus. **Diese Werte als Anfangswerte verwenden** (*Use These Values as the Initial Values*) startet die nächste Ausführung mit den gefundenen Parametern.

#### Ergebnisse verwenden



<a id="fig:regression-use"></a>
![<span id="fig:regression-use" data-label="fig:regression-use"></span>Was Fertig stellen (<em>Finish</em>) mit den Parametern macht.](images/screens_regression/step8.png)

*Abbildung 8: <span id="fig:regression-use" data-label="fig:regression-use"></span>Was Fertig stellen (<em>Finish</em>) mit den Parametern macht.*



Setzen Sie Häkchen bei dem, was **Fertig stellen** mit den Parametern machen soll:

- **Parameter in ein Stoffdatenpaket des Fließbilds schreiben (*Write the parameters into a property package of the flowsheet*):** Diese Option erscheint, wenn eine Simulation geöffnet ist und ein Paket des Modells enthält. Der Assistent schreibt nur die Parameter des Paars, und die anderen Paare behalten ihre Werte. Berechnen Sie das Fließbild erneut, um sie zu verwenden.

- **Regressionsfall speichern (*Save the regression case*):** speichert die Komponenten, die Daten, das Modell, die Optionen und das Protokoll in einer .dwrsd-Datei.

- **Parameter zu einer Datenbank für Wechselwirkungsparameter hinzufügen (XML) (*Add the parameters to an interaction parameter database (XML)*):** Ein Stoffdatenpaket kann die Parameter dieser Datei in seinem Editor laden. Wenn die Datei bereits Parameter desselben Paars und Modells enthält, ersetzen die neuen Parameter diese.

- **Tabelle der Punkte exportieren (CSV) (*Export the table of points (CSV)*):** speichert die gemessenen und die berechneten Werte jedes Punkts.

Wenn der Editor eines Stoffdatenpakets den Assistenten für ein Paar geöffnet hat, beginnt der Assistent mit den Komponenten dieses Paars und mit diesem Modell, und Fertig stellen sendet die Parameter zurück an den Editor.

#### Suche nach binären Phasengleichgewichtsdaten {#sub:regression-thermoml}

Die Schaltfläche **Lokale Datenbank durchsuchen** (*Search the Local Database*) des Schritts Experimentelle Daten (*Experimental Data*) durchsucht binäre Phasengleichgewichtsdatensätze in einer Offline-Kopie des NIST-ThermoML-Archivs. Bei der ersten Suche werden Sie gefragt, ob die Datenbank heruntergeladen werden soll (etwa 94 MB, 800 MB nach der Installation); sie wird in `%LOCALAPPDATA%/DWSIM/PhaseEquilibrium` abgelegt, und danach laufen die Suchen offline.

Die Suche findet die Datensätze des Paars, gefiltert nach der Art des Gleichgewichts des Assistenten, und listet sie nach Anzahl der Punkte auf, mit der Art des Gleichgewichts, den Bereichen von T und P, der Messmethode und der Quellenangabe (Autoren, Zeitschrift, Jahr und DOI). Wenn Sie einen Datensatz auswählen, gelangen seine Punkte in die Tabelle: Temperatur, Druck und Stoffmengenanteile der Flüssigkeit sowie bei VLE-Daten die Stoffmengenanteile des Dampfes.

