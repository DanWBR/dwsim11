# Régression de données

L’assistant Régression de données ajuste les paramètres d’interaction binaire d’un paquet de propriétés à des données mesurées d’équilibre de phases d’un couple de constituants. Ouvrez-le avec **Fichier \> Nouvelle étude de régression de données** (*File \> New Data Regression Study*) ou avec la carte **Régression de données** (*Data Regression*) de l’écran d’accueil dans l’interface classique, et avec **Outils \> Régression de données** (*Tools \> Data Regression*) dans l’interface multiplateforme. Il s’ouvre aussi lorsque vous ouvrez un fichier de cas de régression (.dwrsd), et depuis les paramètres d’interaction d’un paquet de propriétés NRTL ou UNIQUAC : avec le bouton **Régression** (*Regress*) à côté d’un couple dans l’interface multiplateforme, et avec **Regress this binary** dans le menu contextuel d’un couple dans l’interface classique.

L’assistant ajuste les paramètres des modèles suivants :

- NRTL (A12 et A21 en cal/mol et le facteur de non-aléatoirité alpha12), UNIQUAC et Wilson (A12 et A21 en cal/mol) ;

- Peng-Robinson, Soave-Redlich-Kwong et Lee-Kesler-Plöcker (kij) ;

- Peng-Robinson-Stryjek-Vera 2 dans les formes de Margules (PRSV2-M) et de van Laar (PRSV2-VL) (kij et kji).

Il accepte les types de données suivants :

- équilibre liquide-vapeur à pression constante (T-x-y), à température constante (P-x-y), ou avec T et P mesurées à chaque point (T-P-x-y) ;

- équilibre liquide-liquide à pression constante (T-x-x), à température constante (P-x-x), ou avec T et P mesurées à chaque point (T-P-x-x) ;

- équilibre solide-liquide des mélanges à eutectique et des solutions solides (températures du liquidus et du solidus).

L’assistant comporte huit étapes, listées sur son côté gauche. Une fois que vous avez vu une étape, vous pouvez y revenir en cliquant sur son nom. Rien ne change en dehors de l’assistant tant que vous ne cliquez pas sur **Terminer** (*Finish*) à la dernière étape, de sorte que vous pouvez exécuter la régression, examiner les résultats, revenir aux données ou au modèle et l’exécuter de nouveau autant de fois que nécessaire.

#### Point de départ



<a id="fig:regression-start"></a>
![<span id="fig:regression-start" data-label="fig:regression-start"></span>Le point de départ de l’assistant Régression de données (<em>Data Regression</em>).](images/screens_regression/step1.png)

*Figure 1: <span id="fig:regression-start" data-label="fig:regression-start"></span>Le point de départ de l’assistant Régression de données (<em>Data Regression</em>).*



Choisissez **Nouvelle régression** (*New Regression*) pour partir d’un tableau vide, **Ouvrir un cas enregistré** (*Open a Saved Case*) pour poursuivre une régression que vous avez enregistrée auparavant, ou **Ouvrir un exemple** (*Open an Example*) pour charger l’un des exemples fournis avec DWSIM. Les exemples couvrent des données ELV, ELL et ESL avec des modèles d’activité et des équations d’état.

L’assistant enregistre les cas sous forme de fichiers texte au format JSON avec l’extension .dwrsd. Il ouvre aussi les fichiers binaires .dwrsd de DWSIM 2 à 10 et les fichiers .dwrsd2 des versions antérieures de DWSIM 11.

#### Constituants



<a id="fig:regression-compounds"></a>
![<span id="fig:regression-compounds" data-label="fig:regression-compounds"></span>Les constituants des données et le type d’équilibre.](images/screens_regression/step2.png)

*Figure 2: <span id="fig:regression-compounds" data-label="fig:regression-compounds"></span>Les constituants des données et le type d’équilibre.*



Saisissez un titre pour la régression, puis choisissez le premier et le second constituant dans les deux listes. Vous pouvez chercher dans une liste par nom, par numéro CAS ou par formule. Les fractions molaires des données (x1 et y1) sont celles du premier constituant, et A12 est le paramètre du premier constituant dans le second.

Choisissez ensuite le type d’équilibre (ELV, ELL, ESL ou solution solide) et ce que les données maintiennent constant : la pression, la température, ou aucune des deux lorsque les deux sont mesurées à chaque point.

#### Données expérimentales



<a id="fig:regression-data"></a>
![<span id="fig:regression-data" data-label="fig:regression-data"></span>Les données expérimentales de la régression.](images/screens_regression/step3.png)

*Figure 3: <span id="fig:regression-data" data-label="fig:regression-data"></span>Les données expérimentales de la régression.*



Lorsque les données maintiennent la pression ou la température constante, saisissez-la dans le champ du haut, dans n’importe quelle unité. Le tableau comporte une ligne par point et une colonne par valeur mesurée. Choisissez les unités des températures et des pressions du tableau dans les listes situées au-dessus de celui-ci. Si vous décochez un point dans la colonne **Utiliser** (*Use*), la régression l’écarte, et le point reste dans le tableau.

Il existe cinq façons de remplir le tableau :

- **Saisir les points :** cliquez sur **Ajouter une ligne** (*Add Row*) et saisissez les valeurs de chaque point.

- **Coller depuis un tableur :** copiez un bloc de cellules dans un tableur, cliquez sur la première cellule du tableau et appuyez sur Ctrl+V. Le bloc remplit le tableau à partir de cette cellule, et le tableau reçoit de nouvelles lignes lorsque le bloc dépasse la dernière. **Coller depuis le presse-papiers** (*Paste From the Clipboard*) fait de même avec le tableau entier.

- **Import a file:** pick an XLSX workbook (the wizard reads its first sheet) or a CSV, TSV or TXT file in **Import the points from a file**. When the first row has titles such as T, P, x1, y1 (x1 and x2 for LLE, x1, Liquidus T and Solidus T for SLE, T, g1 and g2 for activity coefficients at infinite dilution), the wizard places each column by its title, and it reads the unit of a title such as `T (K)` or `P / kPa`. When the file doesn’t have titles, the columns go in the order of the table. With **An import replaces the points of the table** ticked, the import takes the place of the points that the table had.

- **Rechercher dans la KDB** (*Search the KDB*) : télécharge les données ELV du couple depuis la Korean Thermophysical Properties Data Bank.

- **Rechercher dans la base de données locale** (*Search the Local Database*) : effectue une recherche dans la base de données locale d’équilibres de phases, que décrit la section [Recherche de données d’équilibre de phases binaires](#sub:regression-thermoml).

Lorsqu’un point ELV a une composition et une température ou une pression, **Calculer les valeurs manquantes** (*Calculate the Missing Values*) calcule les valeurs vides du point (T, P, x1 ou y1) avec un modèle et les paramètres de sa banque de données : le point de bulle à partir d’une composition liquide, ou le point de rosée à partir d’une composition vapeur.

Sous le tableau, l’assistant vérifie les données au fur et à mesure de la saisie : il signale les fractions molaires hors de l’intervalle 0 à 1, les valeurs vides dont les données ont besoin, les points qui répètent un point précédent, et un tableau qui contient moins de points que le modèle n’a de paramètres. Le graphique affiche les points.

Pour les données T-x-y et P-x-y, l’assistant effectue aussi le test des aires de Herington. Il calcule les coefficients d’activité à partir des données avec une vapeur idéale et les pressions de vapeur des constituants, et il compare les aires de $\ln(\gamma_{1}/\gamma_{2})$ au-dessus et au-dessous de zéro en fonction de $x_{1}$ . D est l’aire nette rapportée à l’aire totale, en pourcentage. Les données isobares réussissent le test lorsque $D-J<10$ , où $J=150\,(T_{max}-T_{min})/T_{min}$ , et les données isothermes le réussissent lorsque $D<10$ . Les données couvrent rarement x1 de 0 à 1, donc considérez le test comme une indication. Si les données échouent au test, vérifiez les compositions de la vapeur, ou ajustez uniquement les températures ou les pressions.

The regression can fit more than one table at once. **Add a Data Set** adds a table of another kind: T-x-y, P-x-y or T-P-x-y VLE, LLE, activity coefficients at infinite dilution, or azeotropes. Each set has its own table, its own constant temperature or pressure, and its own weight, and **Data set in the table** picks the set that the table shows. **Remove This Data Set** deletes the set in the table. The main data, whose kind the Compounds step picks, always stays.

- **Activity coefficients at infinite dilution:** each point has the temperature and the activity coefficient at infinite dilution of the first compound in the second (g1), of the second in the first (g2), or both. The model calculates them at a mole fraction of 1E-8, and they need an activity model (NRTL, UNIQUAC or Wilson).

- **Azeotropes:** each point has the temperature, the pressure and the mole fraction of the first compound in the azeotrope. The model calculates the bubble point of that liquid at that pressure, and the regression compares the bubble temperature with the measured one and the composition of the vapor with that of the liquid, since both are the same at an azeotrope.

With more than one data set, the objective adds the mean of the squared deviations of each set times its weight. So that sets of different kinds can be added, the deviations of temperatures and pressures are divided by the measured values, those of mole fractions are taken as they are, and those of activity coefficients are taken on a log scale, all in percent. A weight of 0 leaves a set out of the fit, and the results still show how the model predicts it.

#### Modèle



<a id="fig:regression-model"></a>
![<span id="fig:regression-model" data-label="fig:regression-model"></span>Le modèle et ses paramètres.](images/screens_regression/step4.png)

*Figure 4: <span id="fig:regression-model" data-label="fig:regression-model"></span>Le modèle et ses paramètres.*



L’assistant recommande jusqu’à trois modèles pour les constituants et les données : des modèles d’activité (NRTL, UNIQUAC, Wilson) pour l’ELV de constituants polaires à basse pression, pour l’ELL et pour l’ESL, et des équations d’état pour les hydrocarbures, les gaz et les pressions supérieures à 10 bar. Lee-Kesler-Plöcker passe en premier lorsqu’un gaz léger tel que l’hydrogène rencontre un constituant plus lourd. Vous pouvez choisir n’importe quel autre modèle de la liste. Le modèle de Wilson ne peut pas décrire deux phases liquides, c’est pourquoi l’assistant ne le propose pas pour les données ELL.

Le tableau des paramètres contient la valeur initiale et les limites de chaque paramètre. Cochez **Fixe** (*Fixed*) pour maintenir un paramètre à sa valeur initiale, par exemple alpha12 de NRTL à 0.3. Une bonne valeur initiale est importante, parce que deux jeux de paramètres différents peuvent décrire quelques points aussi bien l’un que l’autre. Les boutons sous le tableau vous y aident :

- **Estimer avec UNIFAC** (*Estimate With UNIFAC*) et **Estimer avec Modified UNIFAC (Dortmund)** (*Estimate With Modified UNIFAC (Dortmund)*) : ajustent les paramètres du modèle d’activité aux coefficients d’activité que prédit UNIFAC à partir de la structure des constituants.

- **Utiliser les valeurs de la banque de données** (*Use the Databank Values*) : reprend les paramètres que la banque de données de DWSIM contient pour le couple, lorsqu’elle en contient.

- **Réinitialiser les paramètres** (*Reset the Parameters*) : revient aux valeurs par défaut et aux limites du modèle.

With **Ideal vapor** ticked, the fugacity coefficients of the vapor are 1 and all the non-ideality sits in the liquid; unticked, Peng-Robinson calculates the vapor. Use the parameters in the simulation with the same choice. For UNIQUAC and NRTL and data at more than one temperature, **Temperature dependence of A12 and A21** fits A12 and A21 as $A+B\,T$ or $A+B\,T+C\,T^{2}$ , with T in K, to all the points of all the data sets at once, and alpha12 stays constant. When the data are a single table, the wizard first fits the parameters at each temperature and passes a line or a parabola through them, and the fit of all the points starts from there. When there are several data sets, $A+B\,T+C\,T^{2}$ starts from $A+B\,T$ . The result has A, B and C of both parameters. If parameters fitted to activity coefficients at infinite dilution predict two liquids where the data don’t have them, a free alpha12 may help.

#### Options de la régression



<a id="fig:regression-options"></a>
![<span id="fig:regression-options" data-label="fig:regression-options"></span>Les options de la régression.](images/screens_regression/step5.png)

*Figure 5: <span id="fig:regression-options" data-label="fig:regression-options"></span>Les options de la régression.*



The regression minimizes the sum of the squared deviations between the values that the model calculates and the measured ones. For VLE data, it can minimize the deviations of the bubble temperature or pressure and of the vapor mole fraction (recommended), of the temperature or pressure only, or of the vapor composition only. For LLE data, it minimizes the deviations of the compositions of both liquids, and for SLE data, those of the liquidus and solidus temperatures. With **Relative deviations** ticked, each deviation is divided by the measured value, so that small values weigh as much as large ones. With more than one data set, the wizard doesn’t show **Relative deviations**, because the deviations of temperatures and pressures are always relative then.

Les valeurs par défaut conviennent à la plupart des données : IPOPT comme optimiseur, une tolérance de 1E-5 et 250 itérations. Si IPOPT ne s’éloigne pas des valeurs initiales, l’assistant poursuit avec Limited Memory BFGS à partir de celles-ci et l’indique dans les résultats. La liste des optimiseurs comprend aussi Truncated Newton, Nelder-Mead Simplex Downhill et les méthodes stochastiques de la bibliothèque SwarmOps.

#### Exécution



<a id="fig:regression-run"></a>
![<span id="fig:regression-run" data-label="fig:regression-run"></span>L’exécution de la régression, avec la fonction objectif à chaque évaluation.](images/screens_regression/step6.png)

*Figure 6: <span id="fig:regression-run" data-label="fig:regression-run"></span>L’exécution de la régression, avec la fonction objectif à chaque évaluation.*



Cliquez sur **Exécuter la régression** (*Run the Regression*). Pendant l’exécution, le graphique suit la fonction objectif à chaque évaluation et la meilleure valeur obtenue jusque-là, et le journal liste les paramètres de chaque évaluation. Vous pouvez cliquer sur **Annuler** (*Cancel*) à tout moment ; l’assistant conserve les meilleurs paramètres trouvés jusqu’alors. **Calculer avec les valeurs initiales** (*Calculate With the Initial Values*) calcule les points une seule fois avec les valeurs initiales, sans l’optimiseur, afin que vous puissiez voir à quelle distance des données le modèle démarre.

Si vous modifiez les données, le modèle ou les options après une exécution, l’assistant vous demande d’exécuter de nouveau la régression avant de continuer.

#### Résultats



<a id="fig:regression-results"></a>
![<span id="fig:regression-results" data-label="fig:regression-results"></span>Les résultats : les paramètres, les écarts et le diagramme de phases.](images/screens_regression/step7.png)

*Figure 7: <span id="fig:regression-results" data-label="fig:regression-results"></span>Les résultats : les paramètres, les écarts et le diagramme de phases.*



Le résumé liste les paramètres et, pour chaque grandeur mesurée, l’écart absolu moyen (AAD), l’écart relatif absolu moyen (AARD, en pourcentage, avec les températures en K) et le plus grand écart avec son point. Il avertit aussi lorsqu’un paramètre a abouti sur l’une de ses limites, lorsque l’optimiseur a utilisé toutes ses itérations, lorsque le modèle n’a pas pu calculer certains points, et lorsqu’un écart est important.

With more than one data set, the summary lists the deviations of each set, and **Data set** picks the set that the chart and the table show. For activity coefficients at infinite dilution, the chart shows them against the temperature. For azeotropes, it shows the measured temperatures and the bubble temperatures that the model calculates at the composition and the pressure of each azeotrope.

Le graphique affiche le diagramme de phases avec les points mesurés et les courbes du modèle, les valeurs que calcule le modèle en fonction des valeurs mesurées, ou l’écart relatif de chaque point. Pour les données T-x-y, P-x-y et ESL, les courbes du diagramme de phases couvrent toute la plage de composition. Le tableau sous le graphique liste les valeurs mesurées et calculées de chaque point.

Pour améliorer l’ajustement, revenez aux données, au modèle ou aux options avec les étapes de gauche, puis exécutez de nouveau la régression. **Utiliser ces valeurs comme valeurs initiales** (*Use These Values as the Initial Values*) fait partir l’exécution suivante des paramètres trouvés.

#### Utiliser les résultats



<a id="fig:regression-use"></a>
![<span id="fig:regression-use" data-label="fig:regression-use"></span>Ce que fait Terminer (<em>Finish</em>) avec les paramètres.](images/screens_regression/step8.png)

*Figure 8: <span id="fig:regression-use" data-label="fig:regression-use"></span>Ce que fait Terminer (<em>Finish</em>) avec les paramètres.*



Cochez ce que fait **Terminer** avec les paramètres :

- **Écrire les paramètres dans un paquet de propriétés du schéma de procédé** (*Write the parameters into a property package of the flowsheet*) : cette option apparaît lorsqu’une simulation est ouverte et contient un paquet du modèle. L’assistant écrit uniquement les paramètres du couple, et les autres couples conservent leurs valeurs. Résolvez de nouveau le schéma de procédé pour les utiliser.

- **Enregistrer le cas de régression** (*Save the regression case*) : enregistre les constituants, les données, le modèle, les options et le journal dans un fichier .dwrsd.

- **Ajouter les paramètres à une base de données de paramètres d’interaction (XML)** (*Add the parameters to an interaction parameter database (XML)*) : un paquet de propriétés peut charger les paramètres de ce fichier dans son éditeur. Lorsque le fichier contient déjà des paramètres du même couple et du même modèle, les nouveaux les remplacent.

- **Exporter le tableau des points (CSV)** (*Export the table of points (CSV)*) : enregistre les valeurs mesurées et calculées de chaque point.

Lorsque l’éditeur d’un paquet de propriétés a ouvert l’assistant pour un couple, l’assistant démarre sur les constituants de ce couple et sur ce modèle, et Terminer renvoie les paramètres à l’éditeur.

#### Recherche de données d’équilibre de phases binaires {#sub:regression-thermoml}

Le bouton **Rechercher dans la base de données locale** (*Search the Local Database*) de l’étape Données expérimentales (*Experimental Data*) recherche des jeux de données d’équilibre de phases binaires dans une copie hors ligne de l’archive NIST ThermoML. La première recherche propose de télécharger la base de données (environ 94 MB, 800 MB une fois installée), qui est placée dans `%LOCALAPPDATA%/DWSIM/PhaseEquilibrium` ; les recherches se font ensuite hors ligne.

La recherche trouve les jeux de données du couple, filtrés selon le type d’équilibre de l’assistant, et les liste par nombre de points, avec le type d’équilibre, les plages de T et de P, la méthode de mesure et la référence (auteurs, revue, année et DOI). Lorsque vous choisissez un jeu de données, ses points sont placés dans le tableau : température, pression et fractions molaires du liquide, ainsi que les fractions molaires de la vapeur pour les données ELV.

