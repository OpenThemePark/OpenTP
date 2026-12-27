# Suivi de compréhension des fonctions

- SHA-256 commun aux deux relevés : `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`
- Total inventorié : 16049
- Dossiers r12 : 1307
- Sans dossier : 14742
- Sans fiche : 15985
- En attente : 0
- Partiel revu : 42
- Compris revu : 22
- Émulation/C#/Godot : non mesurés

## Fiches évaluées

### 00418f60 — SAM_BuildBindings
- Rôle : Construire la table associant les descripteurs du schéma aux emplacements de stockage.
- Appelants : Initialisation à 0041b32f via 0040493a ; autres schémas à 0041b1bf, 0041b26f, 0041b2cf.
- Entrées : ECX = objet schéma ; vtable +0 pour le descripteur indexé, +4 pour la base de stockage. Aucun argument empilé.
- Sorties : Pointeur de table écrit à ECX+4 ; RET simple, aucun statut utilisé par 0041b32f.
- Effets : Compte jusqu’au type 12, demande 12 octets par entrée. Pour 00a01a60, 588 enregistrements avant sentinelle ; 004190d7 inscrit notamment 00a02260 pour MaxExperience, indice 199. Appelle ensuite 00419830(1). Vérification : tools/staff_sam_binding_x86.py (deux arènes, arrêt avant 00419108).
- Inconnues : Échec d’allocation, tableaux complexes et effets de l’initialisation finale à confirmer.
- État : partial ; revue : Astra
- Preuve : `ev_f298050877bf0ae6e5dbdcd48d7568ff8c8c4cb687b5e135ffe872c648c93eb5`

### 00419b20 — SAM_LoadFile
- Rôle : Lire un fichier et confier son tampon au parseur du schéma.
- Appelants : 00648070 via 00402b1c : 00648207 pour Standard.sam puis 0064823e et éventuellement 006482a8.
- Entrées : ECX schéma ; pile : chemin, option transmise au parseur.
- Sorties : EAX = 0 sur échec de taille, 1 si taille nulle, sinon statut du parseur sur succès de lecture ; RET 8.
- Effets : Demande taille à 007cc5f0 puis taille+1 octets. Lecture 007cbe80, terminaison NUL à 00419bab, appel 00419cd0, libération 007cbb90 sur chemin normal. Option nulle : initialisation demandée au parseur. Vérification : PE 00419b20..00419bc6 ; tools/staff_sam_value_x86.py teste le parseur seul.
- Inconnues : Contrat exact des lectures partielles, erreurs et surcharges de niveaux à vérifier.
- État : partial ; revue : Astra
- Preuve : `ev_2075021b7da515a39119dde1587f0a7b68a457a941113f9f30518c94543262ae`

### 00419cd0 — SAM_ParseBuffer
- Rôle : Interpréter un tampon SAM modifiable avec les liaisons du schéma courant.
- Appelants : 00419baf et 00419c85 via 0040a5ce.
- Entrées : ECX schéma ; pile : nom de source, tampon terminé par NUL, option de réinitialisation.
- Sorties : EAX = statut (1 sur les deux lignes valides testées) ; RET 12.
- Effets : Option nulle : appelle 00419830(0). Retire les CR en place. Pour la clé MaxExperience, 0041a256 écrit un DWORD à la destination liée : 100000 sur la ligne 518 de Standard.sam, 76543 sur la variante. Aucun voisin modifié dans ces essais. Vérification : tools/staff_sam_value_x86.py, option 1.
- Inconnues : Grammaire complète, diagnostics, option 0 et cumul des surcharges non testés de bout en bout.
- État : partial ; revue : Astra
- Preuve : `ev_2b609e57e989cf7d5b92e21de0533bc41e761b9784362ff95ae034e0097e8778`

### 0041c2a0 — Initialiser les flux et la table de commandes de relecture
- Rôle : Construit trois flux embarqués, classe certaines commandes et prépare le premier enregistrement.
- Appelants : 0041c250 charge le propriétaire global ; 0041c255 appelle le relais 004097aa.
- Entrées : ECX = objet à construire. Les cases non écrites conservent leur état antérieur.
- Sorties : EAX = adresse de l’objet au retour normal (0041c49e). Aucun contrôle du statut des trois ouvertures par cet appelant.
- Effets : Initialise les sous-objets +0x0c, +0x14 et +0x1c, met +0x24 à zéro, écrit 31 classes dont 69 → 6 mais pas 7, active le premier DWORD. Demande trois ouvertures de capacité 512 puis, si autorisé, écrit le code 231 et 128 octets nuls dans le premier flux. Met +8 à zéro. Les deux traces de construction complète sur objet délocalisé conservent +0x50 intact.
- Inconnues : État final des trois flux si une ouverture échoue ; le reçu de construction complète ne couvre que les ouvertures réussies.
- État : partial ; revue : Astra
- Preuve : `ev_979a4026e79e50b49cec465a06cb89f834ea763bd93d4fb8b0cc42954460b09b`

### 0041c550 — Relayer une demande de lecture au flux associé
- Rôle : Vérifie la présence du flux sous-jacent et lui délègue la lecture sans boucle de reprise.
- Appelants : 0041ddd0 aux sites 0041ddeb, 0041e282 et 0041e2a2 si la table est 0093a0f0 : slot +8 via 004026c1.
- Entrées : ECX pointe sur le wrapper ; [ECX+4] est le flux sous-jacent. Deux arguments sur la pile : tampon destination puis nombre d’octets.
- Sorties : EAX vaut 0xffffffff en l’absence de flux. Sinon le résultat du flux est transmis tel quel, y compris un compte partiel. RET 8 dans les deux cas.
- Effets : 0041c569 appelle le slot +4 ; avec la table 00941a10, cible 007f8dd0. Le relais remplace ECX par le pointeur du flux et conserve l’ordre des arguments. Il ne copie pas lui-même les données et ne modifie pas directement le curseur.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_effc02d10bbe1938722cba65180777285708cf38ea58005a51e59fea9ff29148`

### 0041c580 — Relayer une demande de écriture au flux associé
- Rôle : Vérifie la présence du flux sous-jacent et lui délègue la écriture sans boucle de reprise.
- Appelants : 0041cf40 aux sites 0041cf65, 0041cf73 et 0041cf81 si la table est 0093a0f0 : slot +0x0c via 0040704a.
- Entrées : ECX pointe sur le wrapper ; [ECX+4] est le flux sous-jacent. Deux arguments sur la pile : tampon source puis nombre d’octets.
- Sorties : EAX vaut 0xffffffff en l’absence de flux. Sinon le résultat du flux est transmis tel quel, y compris un compte partiel. RET 8 dans les deux cas.
- Effets : 0041c599 appelle le slot +8 ; avec la table 00941a10, cible 007f8ea0. Le relais remplace ECX par le pointeur du flux et conserve l’ordre des arguments. Il ne copie pas lui-même les données et ne modifie pas directement le curseur.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_440c71f42795a862c44f06b42424adba2f67bc0451a3f47f85208eb2bf8aa974`

### 0041cd50 — Enregistrer un événement réduit à son code
- Rôle : Présente un octet au flux principal, mais transmet le mot de 32 bits entier au diagnostic.
- Appelants : Via 00407e4b aux sites 00489c2a, 00489d12, 0048a7a8, 0048abd2, 0048ac56, 0048ad80, 0048d497 et 0048d528. À 0048d490, le code empilé est 0x37.
- Entrées : ECX = enregistreur, un argument de pile à +4, malgré le prototype décompilé sans argument. RET 4.
- Sorties : Aucun statut dédié : EAX du flux est remplacé avant le diagnostic.
- Effets : Ne fait rien si [ECX+0x24] est non nul ou si [ECX] est nul. Sinon, 0041cd69 demande un octet depuis la pile via le slot +0x0c du sous-objet +0x0c, puis 0041cd78 appelle le diagnostic avec la valeur complète. Le reçu person-replay-constructor-probe-20261215/normal.json confirme 0x12345637 → octet 37 hexadécimal et valeur entière en trace.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_d2001424b2e10379b9be549d6abee987d14da58e4a10877937216317148ee2f5`

### 0041cf40 — Présenter au flux un code et deux mots
- Rôle : Filtre une demande d’enregistrement puis soumet trois champs de largeurs 1, 2 et 2 octets.
- Appelants : Via 00407469 : 00487354 pour la paire 0x3f et 0048dda5 pour la vitesse 0x45.
- Entrées : ECX = enregistreur ; code et deux valeurs sur la pile. Contrairement au prototype décompilé, trois emplacements sont utilisés et RET 0x0c les retire.
- Sorties : Pas de statut de réussite dédié. Les résultats des trois appels virtuels ne commandent ni arrêt ni reprise.
- Effets : Retour immédiat si [ECX+0x24] est non nul ou [ECX] nul. Sinon, appelle le slot +0x0c du sous-objet ECX+0x0c à 0041cf65, 0041cf73 et 0041cf81. Présente l’octet bas du code puis les deux mots bas en ordre x86. À 0041cfa2, appelle le diagnostic avec le code entier et les deux valeurs masquées à 16 bits. Une trace ne prouve pas une écriture complète.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_4b77ddd5f1922bf715fc6a0770be220c0d23979969771b74680bf50f604fedca`

### 00473c20 — Activer un ou deux indicateurs sur l’objet
- Rôle : Modifie les bits bas du premier DWORD pointé; son sens fonctionnel n’est pas établi.
- Appelants : 0047e520 via 00403436 à 0047e577, avec le paramètre 2 égal à 1.
- Entrées : Pointeur vers l’objet (pas le descripteur à +0x04) et entier qui commande la seconde écriture.
- Sorties : EAX contient la valeur finale écrite; pas d’autre sortie identifiée.
- Effets : Après le retour immédiat de 00481b10 via 0040ae57, écrit [objet] OR 1 à 00473c39. Si le second argument est non nul, écrit encore cette valeur OR 0x1000 à 00473c42. Ne lit pas +0x34.
- Inconnues : Signification des bits 1 et 0x1000, identité de l’objet et effet visible en jeu non prouvés; aucun sens caméra ou son attribuable.
- État : partial ; revue : Astra
- Preuve : `ev_3590e672392ab891c627169b2da4489e8ed418be41561d0a6e107166fcff5d92`

### 004748c0 — Calculer quatre bornes autour du nœud sélectionné
- Rôle : Sélectionne un nœud, calcule une marge entière puis limite deux intervalles. Les bornes sont exposées par 00473c90.
- Appelants : Via 00403e4f, notamment le saut terminal 0048d4ec du code 55 et l’appel 0048764a dans 00487270.
- Entrées : Objet 00a14c34, masque 2 à +0x3c, globale 00a25634 et pointeur 00a256a8. Suivant le mode, sélection à +0x60 de l’objet, par +0x68/+0x64 de la référence ou par parcours depuis +0x58 en ignorant le masque 0x2000. Le pointeur à nœud+0x100 donne les deux coordonnées +0xc/+0x10. Configuration via objet+4.
- Sorties : Écrit dans l’ordre 00a17ec0, 00a14c94, 00a183e4, 00a14c20. Le relais 00473c90 les restitue dans l’ordre inverse des paires hautes et basses : 00a183e4, 00a14c20, 00a14c94, 00a17ec0.
- Effets : Source DWORD non signée à configuration+0x268 si 00a25634 & 0x4040, sinon +0x148. Marge = racine carrée tronquée + 1. Calculs sur 32 bits et comparaisons signées. Plancher commun 00a2aa5c ; plafonds exclusifs 00a2aa5c+00a2abe4 et 00a2ab54+00a2ac44. Le reçu token55-downstream-20261215-0742-normal.json couvre 68 cas, dont le défaut sur liste vide à 0047492a.
- Inconnues : Les deux intervalles indexent des cases ParkMap dans 0065e170 (bounds_cells_x86.py). Effet final du code 0x11f sur les cases admissibles à établir.
- État : partial ; revue : Astra
- Preuve : `ev_b381452cfaea7cdde45a4421930314039f37d09138342005ba85d1dfae06c71e`

### 0047c230 — Marquer chaque élément d’une chaîne
- Rôle : Parcourt une chaîne liée et marque chaque élément; nature fonctionnelle inconnue.
- Appelants : 0047e520 via 0040be1a à 0047e588 si [descripteur]&8.
- Entrées : Le pointeur reçu est celui de l’objet, distinct du descripteur qui conditionne l’appel. La tête est à objet+0x54.
- Sorties : Aucun résultat exploité identifié.
- Effets : Si la liste est vide, retourne immédiatement. Sinon, à 0047c23f, appelle 0047a980(objet, élément) via 0040a993. Pose ensuite le bit 0x200000 à élément+0x08 et relit le lien +0x64 après l’appel (0047c253). Pas de lecture directe de +0x34.
- Inconnues : Sens du bit 0x200000 et nature des éléments inconnus; aucun sens caméra ou son prouvé.
- État : partial ; revue : Astra
- Preuve : `ev_29ba901fbc943d4a74f3b4d479efa2957fc4cbc685389407daefcb8aeb940f1b`

### 0047c690 — Transmettre un changement de vitesse du véhicule
- Rôle : Dans la mise à jour des attractions, filtre les demandes identiques ou interdites avant de recalculer une valeur liée à la vitesse. Le nom « caméra » de subsystem-ride.md reste une hypothèse.
- Appelants : 006a6cf0 : à 006a6e29, ignore le cas où [véhicule+0xe0] est nul. Sinon, à 006a6e33..41, passe cet identifiant et la vitesse 16 bits étendue avec signe depuis +0xc0 via 0040504c.
- Entrées : Un indice et une valeur. Le pointeur est lu à 00a14818 + 4 × indice. Le 4 indique la taille d’une case, pas le nombre de cases. Aucun contrôle de bornes local.
- Sorties : Aucun retour exploité observé.
- Effets : Si le pointeur est non nul, que la valeur demandée diffère du DWORD à objet+0x30 et que (00a03c94 est non nul ou le bit 0x8000 de [objet] est absent), appelle 0047e520(objet, valeur, 0) via 0040b6db. Aucune écriture directe. Avec le troisième argument nul, 0047e520 appelle 0048dd90. À 0047e53f..575, D=[objet+4], t=uint32(valeur) × float32(0,01) : le mot haut est mis à zéro avant FILD 64 bits, malgré le MOVSX initial. Écrit la valeur brute en +0x30 et D[+0x4c] × (1−t) + D[+0x50] × t en +0x34, sans bornage visible dans ce calcul. Appelle 00473c20 puis 0047c230 si le descripteur relu porte le bit 0x08.
- Inconnues : Nature exacte de la cible, du champ +0x34 et du drapeau global ; bornes garanties par le producteur de l’identifiant ; domaine réel des vitesses.
- État : partial ; revue : Astra
- Preuve : `ev_e20e864ca1331149d427b0526a34821d971b647f6ac6a3eac3e2cb0ec5e8c94a`

### 00481120 — Trouver un élément par sa position dans une liste
- Rôle : Part du premier élément et avance du nombre de liens demandé. La position zéro désigne la tête.
- Appelants : 0048d7b0 à 0048d7c4 et 0048d7e9 via 00404bb0 (deux appels vérifiés, pas un inventaire exhaustif).
- Entrées : Base B et compteur n sur 32 bits. Dans le chemin 0x3f, B vaut [00a14c34]+0x3c et n est limité aux 16 bits bas.
- Sorties : EAX contient le pointeur obtenu, éventuellement nul. Les instructions 0048112b..39 et les deux écritures de EAX par l’appelant contredisent le retour void du pseudocode.
- Effets : Lit [B+0x18], puis suit n fois le lien +0x64. Aucune écriture de données ni vérification de longueur : un lien nul au dernier saut est renvoyé ; un saut supplémentaire tenterait une lecture à 0x64. Validation contrôlée des positions 0 à 3 sur trois nœuds : tools/rea/token3f-nodes-20261217-r1.json, sans essai au-delà.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_6877358d36e5bab41492195a491c72f64d9c4c2f4d8b36bdaff091c27cece770`

### 00481b10 — Retour immédiat sans traitement
- Rôle : Ne fait aucun traitement dans ce binaire. Le relais est 0040ae57 ; sa destination 00481b10 est un RET, pas un nouveau saut.
- Appelants : 00473c20 à 00473c26, via 0040ae57.
- Entrées : À 00473c25, l’appelant empile le pointeur d’objet ESI. La fonction ne le lit pas.
- Sorties : EAX conservé, aucun résultat produit.
- Effets : Seule instruction : C3 à 00481b10. RET dépile l’adresse de retour, sans écriture de données. L’appelant retire son argument à 00473c31.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_661ba44016bb728d69c1b755f6d227079c914f1a4195529c124edfcac1675ffa`

### 00489dd0 — Renuméroter une chaîne à partir du nœud fourni
- Rôle : Attribue des numéros consécutifs jusqu’au dernier nœud, en conservant le préfixe de la liste.
- Appelants : Sites directs vers le relais 00405808 : 004734fb (sous condition), 00475ef5, 00476062, 004762a7, 00476868 et 00476a4b.
- Entrées : Un pointeur sur la pile. Nul : aucun traitement. Sinon, chaîne terminée par zéro, précédent à +0x68 et suivant à +0x64.
- Sorties : Résultats en mémoire ; pas de valeur de retour dédiée.
- Effets : Sans précédent, part de zéro ; sinon part du premier DWORD du précédent plus un modulo 2^32. Écrit à +0 le compteur entier et à +0x6c sa conversion flottante simple précision (FILD du qword étendu par zéro puis FSTP, pas une copie de bits). Incrémente modulo 2^32 par nœud. Ne modifie pas les liens. Voir 00489ddd..00489e02.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_fef10f434a6fecff79d85d08e3ea03505acca5cd889b4896d99c022ce13bb6d9`

### 0048d490 — Traiter le code 55 puis actualiser les paramètres de l’objet courant
- Rôle : Demande l’enregistrement du code 55 avant de modifier les indicateurs de l’objet et de transférer le contrôle à 004748c0.
- Appelants : Deux sites directs via 00409aa7 : 0041de49 dans le répartiteur de relecture et 0041e7cd après le saut de table 0041e7c6.
- Entrées : Pas d’argument explicite. Enregistreur global 00a03c70, objet relu dans 00a14c34 après la demande, indicateurs 00a2560c, 00a25640, 00a25634. Le premier accès à l’objet exige un pointeur valide.
- Sorties : Pas de retour propre : saut terminal 0048d4ec → 00403e4f → 004748c0.
- Effets : 0041cd50 reçoit 0x37. Efface ensuite 0x2000 du premier DWORD de l’objet. Si 00a2560c et 00a25640 valent 2, que l’objet relu existe et que le premier octet de la structure pointée par objet+4 contient le masque 0x02, efface 0x4040 dans 00a25634. Sur le chemin normal, fixe ensuite 00a25640 à 0 et 00a2560c à 1. Voir tools/rea/token55-slice-20261215-0701-normal.json.
- Inconnues : Signification en jeu des deux états et de la transition, au-delà des modifications observées.
- État : partial ; revue : Astra
- Preuve : `ev_dd3a6680091c57edd46b5f7b7aee056f630896ab52270b8eeed8b6d3b7b95c0c`

### 0048d7b0 — Relire deux positions successives pour l’événement 0x3f
- Rôle : Sélectionne deux éléments dans l’ordre du flux et transmet chaque sélection au traitement suivant.
- Appelants : 0041ddd0, classe 6, branche 0x3f : 0041e311 via 004020d6. Le code 0x45 utilise un autre gestionnaire.
- Entrées : Deux arguments ramenés séparément à leurs 16 bits bas. Le pointeur propriétaire 00a14c34 est relu avant la deuxième sélection.
- Sorties : Deux publications successives à 00a255b0 ; aucun retour exploité par le répartiteur.
- Effets : À chaque étape, appelle 00481120 sur propriétaire+0x3c, publie EAX puis appelle 00487270(1), même si EAX vaut zéro. Les 32 cas de tools/rea/token3f-nodes-20261217-r1.json vérifient les lectures, publications et appels, avec 00487270 simulée.
- Inconnues : Numérotation établie sur les chemins 00489dd0 et 0048a480, mais pas pour toutes les mutations. Stabilité de l’ordre, borne sur 16 bits et sens en jeu à confirmer. Voir docs/decompile/ride-speed-recorder.md.
- État : partial ; revue : Astra
- Preuve : `ev_30f81b9a481b7e267328adbad25f4256ebf4a8937d6833dc6b5f8a0174706efe`

### 0048dd90 — Préparer l’événement de vitesse 0x45
- Rôle : Demande l’enregistrement de la valeur brute avec l’identifiant interne de l’objet, avant le calcul de la valeur dérivée.
- Appelants : 0047e520 au site 0047e537 via 00402658 si le troisième argument de l’appelant est nul.
- Entrées : Pointeur objet valide et valeur brute sur la pile. Lit le mot à objet+0x14, pas l’indice initial de la table.
- Sorties : Aucun résultat dédié. L’appel ne garantit ni émission ni écriture physique.
- Effets : 0048dd99 charge seulement DX. Le haut de EDX reste inchangé. À 0048dda5, appelle 0041cf40 via 00407469 avec ECX=00a03c70 et trois arguments : 0x45, EDX et la valeur brute. Seuls les mots bas des deux derniers arguments sont présentés au flux si les gardes le permettent.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_bb32f1302fe4a46ec4a5e48d9ca519947a524b0833ff0fc71c2e2174ce5bf0e4`

### 0048ddc0 — Transmettre la demande 0x45 puis marquer l’objet retrouvé
- Rôle : Soumet la vitesse au filtre puis active le bit qui bloque les demandes suivantes lorsque 00a03c94 vaut zéro. Ce marquage ne certifie pas une modification de vitesse.
- Appelants : 0041ddd0 à 0041e2f3 via 0040454d, après deux lectures complètes du code 0x45.
- Entrées : Deux arguments sur la pile : indice puis valeur. Le lecteur les étend sans signe depuis 16 bits. Pas de contrôle local des bornes.
- Sorties : EAX contient la case relue (pointeur ou zéro) à la sortie ; le répartiteur ignore cette valeur et renvoie 1.
- Effets : 0048ddcb appelle 0047c690 via 0040504c. Après son retour, 0048ddd0 recharge le pointeur à 00a14818 + 4 × indice. Si non nul, écrit le premier DWORD OR 0x8000, même pour un doublon ou si le bit était déjà présent. Voir tools/rea/token45-reader-x86-20261217-r1.json : frontière 0047e520 simulée, aucune validation du changement de vitesse réel.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_fec0f8b2a563873e1d7564294a64f3457e2054e6179af3dadf33765f4aaa5466`

### 004e3a70 — ParkScriptVM_SchedulerTick
- Rôle : Exécuter les scripts arrivés à échéance, sans se limiter aux animations.
- Appelants : 006a50b3 et 006a5be8 via 004031e3 aux ticks pairs ; la cadence est imposée par les appelants.
- Entrées : Aucun argument ; activation 00a486a8, tableau 00a48684, borne 00a48688, temps fourni par 0040519b.
- Sorties : RET simple ; EAX = somme DWORD 00a4869c des retours de l’exécuteur, zéro si inactif.
- Effets : Remet la somme à zéro. Si actif, stocke le temps à 00a48690. Parcourt les indices 1 à borne exclue, borne relue après chaque tour. Ignore les cases vides et temps <= +7ch signé. Si +18h vaut 4, revérifie activation et indice, efface le pointeur puis libère via 007cbb90. Sinon appelle 0040bad7 → 004e3580, cumule EAX puis écrit temps global relu + délai +80h à +7ch. Un état 4 produit pendant cet appel ne libère pas immédiatement la case.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_5729202d70130b3f1c483aa2e940077d5225364c83c624f482013cf65f32d6d8`

### 005beee0 — ATM_IsActive
- Rôle : Lire le drapeau attribué au distributeur.
- Appelants : 00543100 au site 005431f2 ; 006a43a0 au site 006a43ab ; 006a4fd0 au site 006a530a ; 006a5a90 au site 006a5a96 ; 00718190 au site 00718239 ; 0071bdc0 au site 0071be78
- Entrées : ECX = objet ; aucun argument empilé.
- Sorties : AL = octet brut +2fh, sans normalisation ; RET simple.
- Effets : Lecture seule ; EAX supérieur non défini par cette fonction.
- Inconnues : Sens des valeurs du drapeau.
- État : partial ; revue : Astra
- Preuve : `ev_1ce049ff1c8f70626010d6406489849aa7740b881314177642a18524a70857d6`

### 005c1270 — Loan_FindSmallestPayoff
- Rôle : Choisir le premier minimum non nul parmi huit soldes calculés.
- Appelants : 0071ff70 au site 0071ffd8
- Entrées : ECX = objet ; aucun argument empilé.
- Sorties : EAX = indice 0..7 ou 0xffffffff si aucun candidat.
- Effets : P = ECX+34h+20h×i. Si DWORD[P−4] non nul, compare le produit ([P−12]−[P])×[P−8] modulo 2³² en non signé. Ignore zéro ; égalité conserve le premier. Aucune écriture objet.
- Inconnues : Unités des champs financiers.
- État : partial ; revue : Astra
- Preuve : `ev_50aad76234b18cb038bebe47430e1b340fa7a3fe001827759ea292b01fc5fc47`

### 005c47d0 — Challenge_RecordLoss
- Rôle : Traiter la perte et remettre le défi à disposition.
- Appelants : 005c7930 après la rupture anticipée détectée par 005c3db0.
- Entrées : Case du défi, campagne et compteur +5c.
- Sorties : État 1, pertes incrémentées et notification de défaite.
- Effets : Première défaite de type 42 avec effet sur la valeur des actions. La seconde ne le répète pas. Le kiosque reste fermé. Témoin dans tools/native_challenge_10.py.
- Inconnues : Le traitement différé des notifications est hors sonde.
- État : partial ; revue : Astra
- Preuve : `ev_dd26f575b7aefeb18904ca5d757b5c3fb41a63a7ffd96fd0de47313716f0c874`

### 005c8b70 — Challenge_BlocksIngredientOpening
- Rôle : Tester le verrou des commerces pour le défi 42.
- Appelants : 005e1a50, 005e1ff0 et le chemin de réouverture de 005e1dc0.
- Entrées : Tableau des dix défis et objet du parc, champ +218 du descripteur.
- Sorties : Vrai pour l’ingrédient 1 quand un défi de type 42 est en état 3.
- Effets : Lecture des cases actives sans transaction. Témoin dans tools/native_challenge_10.py.
- Inconnues : Vérifier séparément les autres motifs d’interdiction du panneau.
- État : partial ; revue : Astra
- Preuve : `ev_e4a4bf766f8e5d9ae87564229c52fd0cb99c736091dbe19e34a20b5aec8e0195`

### 005d28c0 — Gardener_FindWork
- Rôle : Demander une plante puis décider entre tâche et déplacement de repli.
- Appelants : 0062d810 via 0040b992 ; également 005d21d0 et 005d2309.
- Entrées : ECX jardinier type 20 ; position, état, zone, monde.
- Sorties : RET simple ; cible WORD +5d8h, état +1b4h.
- Effets : 005d2909 appelle 005d2dc0. Copie son ID à 005d2914 ; dans la configuration à proximité retenue, écrit 0x1f et fait placer 15 à +20h. Ne réalise pas à lui seul l’arrosage. Vérification : tools/patrol_gardener_x86.py.
- Inconnues : Fatigue, branches de marche et choix alternatifs à distance.
- État : partial ; revue : Astra
- Preuve : `ev_3dc796beeef726c3f955a98e2eda752a23f25be36e64076f1faf3349fc9f0287`

### 005d2a60 — Gardener_UpdateTaskState
- Rôle : Répartir la mise à jour du jardinier selon son état courant.
- Appelants : 00637647 ; branche inactive vers 0062ca10 à 005d2b3a.
- Entrées : ECX jardinier ; état +1b4h, cible +5d8h, horodatage +5d4h.
- Sorties : RET simple ; effets de tâche et demandes de transition.
- Effets : Sur la branche testée, 0x1f passe à 0x20 si la réservation tient. À durée strictement dépassée, 005d2b0c appelle 005e31b0 puis demande l’état 0. Si réservation perdue, abandon sans traitement. Vérification : tools/patrol_water_x86.py.
- Inconnues : Réponse de mouvement, durée et autres états non couverts intégralement.
- État : partial ; revue : Astra
- Preuve : `ev_f9e52b76f24633325e83ce11dad9b74c718c0d611d26968ce3e18b55afa4bdb2`

### 005d2dc0 — Gardener_SelectAndReservePlant
- Rôle : Parcourir les plantes, retenir une candidature et publier la réservation.
- Appelants : 005d2909 via 004031c5.
- Entrées : ECX jardinier ; pointeur WORD sur pile ; tête ParkMap+1eab88h, lien +14h.
- Sorties : EAX pointe vers le WORD rempli avec l’ID ou zéro ; RET 4.
- Effets : Vérifie indicateur +43h, propriétaire, zone et distance. Demande accès 005e9320 puis trajet 0062eac0. 005d2fb6 appelle 005e3780 : propriétaire +72h et tick +74h. Un trajet refusé ne suffit pas à réserver. Vérification : tools/patrol_gardener_x86.py.
- Inconnues : Comparaison de plusieurs plantes, conditions de portée et chemin réel non vérifiés.
- État : partial ; revue : Astra
- Preuve : `ev_2bfc5db6c94210857f0d5a58d11a6fb90bf1de24a177ddce3017bed2669d9355`

### 005d7260 — Vérifier deux coordonnées de la grille 128 × 128
- Rôle : Accepte uniquement les positions dont les deux coordonnées sont comprises entre 0 et 127 inclus.
- Appelants : Notamment 0067f340 via 00407b67 aux sites 0067f39e, 0067f3f9, 0067f460 et 0067f4b7.
- Entrées : Deux entiers signés de 32 bits sur la pile. Si le premier est négatif, le deuxième n’est pas lu.
- Sorties : EAX = 1 si les deux entiers sont admissibles ; 0 sinon. RET simple.
- Effets : Comparaisons signées JL puis JGE contre 0x80. Aucun accès au contenu des cases, aucune écriture de données ni correction des coordonnées.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_98a0ae022bf59570bf1a40b33657ad24dd299a09051c9c04b701107a8fc57130`

### 005da3d0 — Mechanic_FindWork
- Rôle : Choisir une intervention et contrôler sa zone avant de demander le trajet.
- Appelants : 0062d858 via 00401415 ; également 005da2de.
- Entrées : ECX mécanicien type 4 ; ID +0, rectangle +24ch..+258h, gestionnaire de carte.
- Sorties : RET simple ; cible WORD +5d8h, demande d’état via 005da150.
- Effets : Sélection 005daad0, publication à 005da428 avant filtre 0062c6b0. Si admissible, trajet vers objet+46h. Au refus 005da537 : demande aléatoire 00609f70 puis état 1 ou 0, sans autre sélection directe. Le diagnostic précède le trajet. Vérification : tools/mechanic_zone_choice_x86.py --fallback et --state.
- Inconnues : Réservation, réparation aboutie et branches de fatigue non couvertes intégralement.
- État : partial ; revue : Astra
- Preuve : `ev_509df316562f663ae2586ace63032e4202abe5d2f5781284796f399e3e9f2c27`

### 005daad0 — Mechanic_SelectWorkCandidate
- Rôle : Classer les objets candidats avant le filtre de zone.
- Appelants : 005da41d depuis Mechanic_FindWork via 0040b6ae.
- Entrées : ECX gestionnaire obtenu via 0064e9a0 ; pile : pointeur de sortie, ID mécanicien sur 16 bits. Tête ParkMap+1eab88h.
- Sorties : Écrit un WORD ID ou zéro et rend son pointeur en EAX ; RET 8.
- Effets : Curseur gestionnaire +14h distinct des liens objets +14h. Départ après le curseur valide, successeur nul initial : résultat zéro. Dans la branche +a0h=1, +72h non nul exclut le candidat ; plus petite distance au carré, première égalité conservée. Deux catégories de minima. Vérification : tools/mechanic_cursor_x86.py et tools/mechanic_zone_choice_x86.py.
- Inconnues : Autres critères de panne et priorité métier complète des deux catégories.
- État : partial ; revue : Astra
- Preuve : `ev_b18e56324c8dde168a1ead410aed04a0826b22f5acae333e744d1d0cc9f52005`

### 005e1a50 — Object_CanOpenDuringChallenge
- Rôle : Contrôler la disponibilité de l’ouverture manuelle.
- Appelants : Panneau d’attraction à 0057d3f3.
- Entrées : Objet relié et tableau actif dans le cas testé.
- Sorties : Refus pour un kiosque à saucisses pendant le défi 42 en cours.
- Effets : Consulte 005c8b70 avant d’accepter la commande. Témoin dans tools/native_challenge_10.py.
- Inconnues : Les autres refus du panneau restent à isoler.
- État : partial ; revue : Astra
- Preuve : `ev_d92a679fa1bbf458687c8b86f962a89cc5583a52b6368c292c2c71597337a11c`

### 005e1dc0 — Object_ReopenOnChallengeExpiry
- Rôle : Rouvrir un commerce à la fin du défi.
- Appelants : 00650800 à la demande de 005c73d0.
- Entrées : Objet de la chaîne du parc filtré par ingrédient.
- Sorties : État ouvert écrit en +7c.
- Effets : Le diagnostic de 005e1ec0 laisse atteindre l’écriture d’ouverture. Témoin dans tools/native_challenge_10.py.
- Inconnues : Les modifications graphiques consécutives à cette écriture restent hors sonde.
- État : partial ; revue : Astra
- Preuve : `ev_3a6edd409a31afdaea17281074453307faaaf2d22a50a45350a6fc31b1d43e19`

### 005e1ff0 — Object_CheckOpeningCommand
- Rôle : Vérifier la commande d’ouverture d’un commerce.
- Appelants : Panneau à 0057d42c.
- Entrées : Objet connecté, descripteur +218 et tableau des défis.
- Sorties : Refus du kiosque correspondant en phase active du défi 42.
- Effets : Contrôle le verrou au point 005e2057. Témoin dans tools/native_challenge_10.py.
- Inconnues : Les cas de déconnexion et d’objection finale restent à comparer.
- État : partial ; revue : Astra
- Preuve : `ev_011b32b280a2377ffe513ee846ec06ef791cc4f18be38d6e341ee8cca197e2a7`

### 005e31b0 — Object_CompleteService
- Rôle : Finaliser le traitement de l’objet ; utilisé notamment pour une plante.
- Appelants : 005d2b0c et 005d2d7f ; autres sites 005d57ce et 005d5837.
- Entrées : ECX objet traité ; état et services du monde.
- Sorties : RET simple ; modifications de l’objet.
- Effets : Sur le chemin jardinier, écrit 100.0 à +54h, efface le propriétaire +72h et le champ +78h. Ne pas déduire une animation de ces écritures. Vérification : tools/patrol_water_x86.py.
- Inconnues : Types autres que plante et effets des services simulés.
- État : partial ; revue : Astra
- Preuve : `ev_61d3bb4f8d1288b959542a60d08d64afb208c6815607a8dfdcc563a401c1fb37`

### 005e9230 — Map_DirectionTowardFirstPoint
- Rôle : Classer le vecteur du second point vers le premier en huit secteurs.
- Appelants : 005e95b9 via 0040a5b0 et 005e92fb.
- Entrées : Quatre entiers sur pile : colonne et ligne de la cible, puis colonne et ligne du départ.
- Sorties : Masque dans EAX ; RET simple, nettoyage appelant.
- Effets : Pas de mutation de carte. Nord=1 puis puissances de deux en sens horaire. Axe dominant seulement au-delà du double de l’autre amplitude ; égalité diagonale, points confondus 0x80. Arithmétique signée 32 bits. Vérification : tools/tile_direction_write_x86.py (coordonnées de grille).
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_d2f762025c502b6134dbe83d6eb2bfef4cb968021b13e68fe7b0bf8dbab4d1f4`

### 005e9320 — Object_SelectAccessTile
- Rôle : Choisir une case adjacente admissible, sans calculer un trajet complet.
- Appelants : Jardinier 005d2f4c, balayage 0062570f et autres appels via 0040aa6f.
- Entrées : ECX objet ; pile : pointeur de sortie WORD et indice de référence. Emprise, orientation et configuration.
- Sorties : EAX = pointeur de sortie ; WORD nul si aucun choix ; RET 8.
- Effets : Par position : ligne +1, colonne +1, ligne −1, colonne −1. Type 1 ; distance au carré minimale, première égalité conservée. Si non nul écrit via 0065cba0 le masque de la case gagnante vers l’emprise, pas vers la référence. Vérification : tools/access_choice_x86.py et tools/tile_direction_write_x86.py.
- Inconnues : Configurations hors cache, décalages non nuls et limites de carte non validés.
- État : partial ; revue : Astra
- Preuve : `ev_147adedd7f82f3a43ee9ebf50808a9fb767b5c4a5e2fe798fc12447847ac22f8`

### 00607e90 — GameTime_Construct
- Rôle : Initialiser les deux origines temporelles et la vitesse de l’horloge du parc.
- Appelants : 006474e7 prépare ECX ; 006474f1 appelle 00403a44 pendant la construction de ParkMap.
- Entrées : ECX = ParkMap+428h, huit DWORD ; aucune donnée empilée par l’appelant. Heure locale fournie via [00c68fe8].
- Sorties : EAX = instance, RET simple à 00607f3c.
- Effets : Efface les deux paires de DWORD. Appelle 007d9140 pour le 1er janvier 2000 à minuit à +0 puis pour la date locale de session à +8. Mois/jour/année précédents à +10h/+14h/+18h = 0/0xffffffff/0 ; échelle +1ch = 15000. Ne fait pas avancer le temps.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_9f01d07bc1248d38c44d749eafa10c0e095f3543c30c033b979c47463ab84dff`

### 00609f70 — Peep_SetRandomDest
- Rôle : Chercher une destination aléatoire ; pour certains employés, appliquer la patrouille.
- Appelants : 005da539 après refus de tâche, 005d28ed et 005d1b45.
- Entrées : ECX personne ; type +2, position +5/+7, coins de zone pour les employés.
- Sorties : EAX testé nul/non nul par le mécanicien ; RET simple.
- Effets : Pour les types 4 à 8 et 0x14, selon la branche, efface les candidats extérieurs parmi quatre voisins ; 0062c720 peut rechercher un retour. Ne garantit pas l’arrivée. Vérification : tools/patrol_contains_x86.py et tools/patrol_return_x86.py.
- Inconnues : Branches de contournement, chemin complet des visiteurs et calcul final de trajet.
- État : partial ; revue : Astra
- Preuve : `ev_a39b33d30681b30730682532c75a84108757419b72b1301987f5e686f5cc24b1`

### 0060be00 — Visitor_IsOnSurveyTile
- Rôle : Filtrer les personnes admissibles au relevé des pensées.
- Appelants : 005b088a via 0040c126.
- Entrées : Coordonnées +5 et +7 du visiteur et grille du parc.
- Sorties : Valeur vraie pour les types de case 0, 1, 3, 9 et 10.
- Effets : Lecture des propriétés de la case de la personne. Témoin dans tools/native_challenge_10.py.
- Inconnues : Le rangement des passagers à bord dans toutes les attractions reste à comparer.
- État : partial ; revue : Astra
- Preuve : `ev_b8ec04f44dc3f3a7b0661065a774b439814248e6f56d5553bc7a4bb7a0d8a48a`

### 006256a0 — Patrol_CheckObjectAccess
- Rôle : Vérifier si une case d’accès de l’objet appartient au rectangle.
- Appelants : 0062c6ea via 0040a736 et 006250b3.
- Entrées : ECX pointe sur les quatre coordonnées, pas sur l’employé ; objet sur pile.
- Sorties : Résultat dans AL ; RET 4.
- Effets : Branche plante : balayage colonne puis ligne, 005e9320 peut écrire la direction. Autre branche : contrôle du voisin calculé par 005d92e0 et test de type 1, sans essayer toutes les directions. Vérification : tools/mechanic_direction_x86.py et tools/patrol_gardener_x86.py.
- Inconnues : Critères de branchement pour toutes les familles d’objets et autres masques de direction.
- État : partial ; revue : Astra
- Preuve : `ev_72d01456b5c580c7990547c7c40d7067ab27b02967c1a07b15627c0974d123d5`

### 00626190 — Staff_ConstructFromCandidate
- Rôle : Construire la base de l’employé à partir des paramètres de recrutement.
- Appelants : Constructeurs spécialisés via 00401d66, notamment 005d9b8c pour le mécanicien.
- Entrées : ECX instance ; six emplacements de pile, dont type, salaire et expérience. Au point 006261c0, salaire [ESP+28h], expérience [ESP+2ch].
- Sorties : EAX = instance à 00626304 ; RET 0x18.
- Effets : Initialise les champs communs ; à 006261da salaire vers +214h, à 006261e6 expérience vers +210h. La comparaison de reprise lit seulement cette dernière valeur. Vérification : tools/mechanic_zone_choice_x86.py --ratio.
- Inconnues : Origine de tous les arguments, initialisation complète et abonnements hors tranche vérifiée.
- État : partial ; revue : Astra
- Preuve : `ev_9106437ef586e1a0ac995a620e5ea2af10a28dd00a818f3e464644ab2c1e6dea`

### 006265c0 — Staff_ReceiveBaseMessage
- Rôle : Traiter les messages communs aux métiers, notamment jour et mois.
- Appelants : Relais spécialisés 005d15e5, 005d24d9, 005d34d1, 005d4b57 entre autres.
- Entrées : ECX employé ; pointeur de message sur pile, code via premier slot virtuel.
- Sorties : RET 4 sur chemins étudiés ; pas de valeur métier établie.
- Effets : 0x0b : 00628ca0 puis historique 0062d1a0. 0x0c : lit le salaire +214h, débite et cumule à +1fa58h des statistiques avant les effets mensuels. Ne pas confondre avec l’expérience +210h. Vérification : tools/staff_work_gain_x86.py et docs/decompile/subsystem-peep.md.
- Inconnues : Autres messages et propagation des effets mensuels en partie.
- État : partial ; revue : Astra
- Preuve : `ev_dc6b5ef1c41706d5ab495f9c0756c339bb507432f7536a1ff253da69c5af55c5`

### 00628180 — Staff_SetState
- Rôle : Appliquer une transition commune aux employés, avec effets spécifiques par état.
- Appelants : 005da169 via 00407a9f, sortie éditeur 004d48e9, dépose 00629ce0.
- Entrées : ECX employé ; état demandé DWORD sur pile, ancien état +1b4h.
- Sorties : RET 4 ; état effectif en mémoire, parfois redirection.
- Effets : Pour 1 → 0, copie le tick dans +23ch ; 0 → 0 le met à zéro. État 1 peut rediriger vers 2 via 0062d650. Les demandes 0/1 testées inscrivent 3/15 à +20h ; +5d8h reste inchangé dans le banc. Vérification : tools/mechanic_zone_choice_x86.py --state.
- Inconnues : Autres états de la table, conditions de repos et variantes de service +14h.
- État : partial ; revue : Astra
- Preuve : `ev_2bd6e5c43612194dcdbc2678106fa17a23a3dba744e5f9e6a9c42e0b07e57d34`

### 006287a0 — Staff_UpdateSpecialState
- Rôle : Répartir les états spéciaux partagés du personnel, dont formation et gel.
- Appelants : 005d1f4d, 005d2b43, 005d3da9, 005d5890.
- Entrées : ECX employé ; état +1b4h, état sauvegardé +1b8h et tick.
- Sorties : RET simple ; état ou progression selon branche.
- Effets : Soustrait 4 puis utilise 00628b10/00628adc. État 8 vers 0062aa50. Le gel 0x0b et l’édition 0x0c ne sont pas interchangeables. Vérification : tools/staff_experience_caps_x86.py et docs/decompile/subsystem-staff-activity-history.md.
- Inconnues : Contrats détaillés des autres états et reprise des métiers après gel.
- État : partial ; revue : Astra
- Preuve : `ev_fef30c0e4dec450ea972bdc11589d201d81212d73b3f914ada0146f43fc4fb5a`

### 00628ca0 — Staff_ProcessDailyActivity
- Rôle : Déclencher le calcul quotidien avant les traitements conditionnels.
- Appelants : 00626626 via 0040cee6, message 0x0b.
- Entrées : ECX employé ; compteurs et +26ch signé.
- Sorties : RET simple ; expérience mise à jour avant la collecte de l’historique par l’appelant.
- Effets : Appelle systématiquement 00629650 à 00628cbd, puis teste +26ch. Retour direct si non positif. La collecte 0062d1a0 est un appel distinct à 0062662d. Vérification : tools/staff_work_gain_x86.py.
- Inconnues : Traitements et émissions si +26ch est positif.
- État : partial ; revue : Astra
- Preuve : `ev_bffdb7f32e4a5ea8242330fb41bb4c2b4f4840fc228b044b533db75e0c7f8ec4`

### 00629650 — Staff_ComputeDailyExperienceGain
- Rôle : Appliquer le gain journalier avant la mise en historique.
- Appelants : 00628ca0 à 00628cbd via 00406da7, message 0x0b.
- Entrées : ECX employé ; type +2, compteurs DWORD +280h..+298h, indice +244h, expérience +210h, plafond 00a02260.
- Sorties : RET simple ; nouvelle expérience dans +210h.
- Effets : Fraction en float32 = (travail + recherche) / somme des sept compteurs. Gain métier tronqué ; si gain non nul, supplément pondéré via 00a02428 + 36 × indice. 00629747..4c : si cumul non signé ≥ plafond, écrire plafond − 1, même si gain nul. Ne vide pas les compteurs. Vérification : tools/staff_work_gain_x86.py.
- Inconnues : Total nul, débordements et taux négatifs non caractérisés en exécution réelle.
- État : partial ; revue : Astra
- Preuve : `ev_a9ea4dd28eeb03855628a2581c9f90587c9bcbf534bcd4ff2a6e8c59ef370e31`

### 00629b20 — Staff_HandleDrop
- Rôle : Traiter la dépose d’un employé puis réexaminer son travail.
- Appelants : 006345db via 0040605f, issu notamment de 004d555c et 004d5736.
- Entrées : ECX employé ; argument sur pile avec indice de case sur 16 bits.
- Sorties : RET 4 ; effets sur la zone, le vecteur et le travail, pas de statut établi.
- Effets : Au suffixe 00629bef pour types 4,5,20, mémorise les coins, élargit à la carte et vide le vecteur avant 0062d810. Restaure les coins si premier indice différent de 1 ET dernier différent de 0x4000 ; sinon réinitialise. Traitement supplémentaire 005dae10 pour 4. Vérification : tools/patrol_drop_x86.py.
- Inconnues : Branche précoce état 7, reconstruction du vecteur et continuité complète depuis l’interface.
- État : partial ; revue : Astra
- Preuve : `ev_24e00cd85a4603d637509d002f2ef1975cfdcee94bd5c22a15af218d0001d67e`

### 0062aa50 — Staff_UpdateTraining
- Rôle : Faire progresser la formation et déclencher la fin au seuil.
- Appelants : 006287a0 état 8, site 00628963 via 0040ae9d.
- Entrées : ECX employé ; progression +224h, destination +220h, indice +244h, paramètres 00a022b4/b8/ac.
- Sorties : RET simple ; progression, expérience et état modifiés indirectement.
- Effets : Ajoute le pas, compare signé ; à égalité ou au-dessus, copie +220h vers +218h, efface +220h et +224h. Message 0x175, +234h=100.0, gain et pourcentage sur cumul, plafond inclusif puis 0062d810. Vérification : tools/staff_experience_caps_x86.py.
- Inconnues : Notification, 0062ab90 et service appelé à 0062ab36 sautés dans le banc.
- État : partial ; revue : Astra
- Preuve : `ev_ab437231c7a1e77c5a702d49419839ed9985584d963dadc43b4f17b3eed33d61`

### 0062c490 — Staff_GetPatrolCorners
- Rôle : Convertir les deux coins en indices de carte, dans leur ordre de stockage.
- Appelants : 004d4946, 0058bb64, 005b8797 et 005b8914.
- Entrées : ECX employé ; pile : deux pointeurs WORD. Couples DWORD (+24ch,+250h), (+254h,+258h).
- Sorties : Deux sorties WORD ; RET 8.
- Effets : Chaque indice vaut (128 × ligne + colonne + 1) modulo 65536. Écrit les deux sorties sans normaliser les coins ni modifier le rectangle. Vérification : tools/patrol_corners_x86.py.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_baabfc625ce46e102eecc2c8bb8480520d6615d2dbc0712955a7d64c8d778014`

### 0062c610 — Staff_PatrolContainsTile
- Rôle : Tester l’appartenance à la zone individuelle, bords inclus.
- Appelants : 0060a07d et 0060a1f7 via 00406a78 ; également 005d515f.
- Entrées : ECX employé ; argument masqué à 16 bits ; coins DWORD +24ch..+258h.
- Sorties : EAX booléen 0/1 ; RET 4.
- Effets : Après soustraction de 1 sur 32 bits, colonne = bits bas & 127, ligne = décalage logique de 7. Trie séparément les axes en registres, rejette par JL/JG signés, aucune écriture du rectangle. Vérification : tools/patrol_contains_x86.py.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_d821ffaf06482d0bd8106db0bdd0ae6c1df7b0f4d3869a9fa6ab82fd1088ef63`

### 0062c6b0 — Staff_IsObjectInPatrol
- Rôle : Court-circuiter le contrôle des objets pour les deux sentinelles de carte complète.
- Appelants : Jardinier 005d2e4a et mécanicien 005da447 via 00401159.
- Entrées : ECX employé, pointeur objet sur pile ; coins à partir de +24ch.
- Sorties : AL booléen, ne pas interpréter le DWORD complet ; RET 4.
- Effets : Calcule les deux indices sur 16 bits. Pour 1 puis 0x4000 dans cet ordre, AL=1 sans examiner l’objet. Sinon transmet l’objet à 006256a0 avec ECX déplacé de +24ch ; les effets du calcul d’accès restent possibles. Vérification : tools/mechanic_zone_choice_x86.py et tools/patrol_gardener_x86.py.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_9efb1421cc6254bc41128c33b1641f58f382797bc193bd378c73f567e9fc753a`

### 0062c720 — Staff_FindPatrolTile
- Rôle : Chercher une destination accessible dans le rectangle individuel.
- Appelants : 00609f70 à 0060a088, 0060a403 et 0060a474 via 0040af10.
- Entrées : ECX employé ; coins, générateur et carte.
- Sorties : EAX=1 si destination acceptée, sinon 0 après épuisement ; RET simple.
- Effets : Tire deux coordonnées, vérifie la grille et le type 1, demande 0062eb10 au centre de la case. Au plus 30 essais ; diagnostic 009d2ad8 puis 00638960 à l’échec. Vérification : tools/patrol_return_x86.py.
- Inconnues : Portée du service de temporisation et issue réelle du déplacement.
- État : partial ; revue : Astra
- Preuve : `ev_7d3262737771f96b785ba20757ee8179ea445dacc7658ee9db871d3a24d19713`

### 0062ca10 — Staff_CheckIdleWork
- Rôle : Décider si un employé inactif doit relancer sa recherche de travail.
- Appelants : Mécanicien 005da32c, jardinier 005d2b3a et autres métiers via 0040ae52.
- Entrées : ECX employé ; +210h DWORD non signé, +23ch base temporelle, diviseur signé 00a02260, tick [00ade6b0]+1eab40h.
- Sorties : RET simple ; pas de résultat métier consommé.
- Effets : Seuil DWORD = base − trunc((1 − expérience / maximum) × −50). Division x87, conversion 0086fab0, soustraction sur 32 bits. 0062ca57 JBE : seule une valeur non signée strictement supérieure appelle 0062d810 avec le même employé. Aucun compteur incrémenté ici. Vérification : tools/mechanic_zone_choice_x86.py --retry et --ratio (maximum positif).
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_9180b5bcbf997639fa33823fe5972bbf6f9bc03f38315f442a9498eaecd673d7`

### 0062d810 — Staff_DispatchWork
- Rôle : Distribuer la recherche de travail selon le type.
- Appelants : 0062ca5b, 0062ab3d, 00629c8d et 00629d51 via 0040c5ea.
- Entrées : ECX employé ; type octet +2, état et +234h.
- Sorties : RET simple ; mutations déléguées au métier.
- Effets : Types 4/5/6/7/8/20 : mécanicien, entretien, animateur, garde, chercheur, jardinier. Après retour, contrôle +234h puis éventuellement catégorie 0062b010. États 0/1 sortent sans relance directe. Vérification : tools/patrol_drop_x86.py et tools/mechanic_zone_choice_x86.py.
- Inconnues : Suite des catégories 2 et 7, effets complets des six métiers.
- État : partial ; revue : Astra
- Preuve : `ev_1fe1546f92c5769e81de1e9a8d2ed7988407aa9879d8259ec8ab36c1398afadb`

### 00648070 — ParkMap_LoadSAM
- Rôle : Orchestrer les paramètres globaux et les surcharges du niveau avant les blocs du parc.
- Appelants : 0042852d via 00406438 ; appelant teste EAX à 00428532.
- Entrées : ECX = ParkMap [00aa1484] ; pile : pointeur vers le chemin du niveau, utilisé à 00648214.
- Sorties : EAX = statut local [ESP+18h] à 006488c3, zéro traité comme échec ; RET 4.
- Effets : Sur schéma 00a01a60, demande Standard.sam option 0 à 00648207, puis fichier du niveau option 1 à 0064823e et complément conditionnel à 006482a8. Branche online séparée. Charge des sous-systèmes et modifie les champs de carte. 00648360 est une instruction interne. Vérification : docs/decompile/subsystem-parkmap.md et PE 00648070..006488de.
- Inconnues : Ordre effectivement observé pour chaque niveau, fichiers absents et échecs partiels des sous-systèmes.
- État : partial ; revue : Astra
- Preuve : `ev_ac5ccc00cc37f8fbe213e7707fb311b4bf2ef4aefa1c63bf4502da78f90381ba`

### 006491f0 — Retirer un nœud actif et le remettre en réserve
- Rôle : Raccorde les voisins et remet le nœud en tête de la liste libre. L’allocation inverse est documentée pour 00649270 dans docs/decompile/native-animation-request.md.
- Appelants : Appelée par 00649450 au site 00649858, via 00409bbf.
- Entrées : ECX : nœud de liste. Son premier DWORD contient le pointeur p vers l’objet, distinct du nœud.
- Sorties : Aucun résultat de retour documenté.
- Effets : Raccorde les voisins aux offsets +8 et +0c : si +8 est non nul, écrit son +0c avec l’autre voisin ; si +0c est non nul, écrit son +8 avec l’autre ; sinon, la tête 00aa116c reçoit le voisin +8. Efface ensuite les deux liens, empile le nœud via +10 sur 00ad39a4, appelle 00638160([nœud]) via 00401393, puis efface [nœud]. 00638160 → 0040cdfb → 007ca4e0 : si p est nul, aucun effet sur l’allocateur. Sinon décrémente le compteur global 00c59680 avant le contrôle, puis 00405605 → 007ca1e0 avec ECX=00c59650. Pour H=p−0x10, si ([H+4] & 0xff00) ≠ 0xca00, retour à 007ca294 sans réinsertion. Sinon marque [H+4]=0xaaaa, retire H de sa liste et le réinsère par adresse dans la liste des blocs libres (007ca204..23b). Fusionne avec le précédent puis le suivant si contigus et différents de la sentinelle ECX_initial+4, en récupérant 0x10 octets par en-tête absorbé (007ca23e..292). Il s’agit d’un réemploi interne, pas d’une restitution directe au système.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_0bf9d8ea1aee56298e820be8ddd4d98c6d12961e2ac4c5a9acd303cf38b1e688`

### 00652860 — Sound_PlayAtPos
- Rôle : Demander un son positionné à partir de coordonnées entières.
- Appelants : Météo à 00642420 via 00402dab. EBX mis à zéro à 00642239 ; tonnerre : (0, [00ae0118], 0x20, X, Y, Z). Autres sites : 0042f210 (0, [00ae0124], 0x5f), 0047a67a (0, [00ae0120], 0x0c), 00500e64 (0, [00ae0124], ID fourni à 00500e50, coordonnées nulles ; EAX transmis). 0050644d/0050650c/005068b6 : EBX mis à zéro à 005062ad, catégorie [00ae0124], IDs 0x1d/0xb7/0x1f.
- Entrées : Six DWORD sur pile, nettoyage appelant (+18h). Argument opaque, catégorie, ID, X/Y/Z signés. La météo convertit les flottants +5ch/+60h/+64h via 0086fab0.
- Sorties : EAX nul si bloqué ; sinon retour virtuel propagé sans transformation. RET simple.
- Effets : Si 00adf07c, 00adf088 ou ID nul, aucun appel. Sinon prépare à ESP+0ch les sept DWORD : 0093ed3c, catégorie, ID, X/Y/Z convertis en float32 par FILD/FSTP, zéro. À 006528db, ECX=[00adf080], slot +8 reçoit séparément le premier argument puis le pointeur du descripteur. Pas de preuve de sortie sonore.
- Inconnues : Rôle du premier argument hors du chemin météo et sens métier du résultat non nul.
- État : partial ; revue : Astra
- Preuve : `ev_c3a8dec85a9189298ebb4ad41b29493fa28f2a100cebf34a44228571c2dda3d2`

### 0065cba0 — Écrire l’octet de direction de case
- Rôle : Remplace la direction sans combinaison avec la valeur précédente.
- Appelants : Via 0040a9f2, notamment 005e95da après le calcul de 005e9230 ; autres sites 00661cf1 et 00661eb7.
- Entrées : ECX = case ; octet bas du DWORD empilé.
- Sorties : AL conserve la valeur écrite, sans statut dédié ; RET 4.
- Effets : Écrit uniquement +0x0d à 0065cba4 ; pas de validation du masque. Voir tools/tile_direction_write_x86.py.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_de3d5d0d66978a77b0f76bb94274ab11cae6418ed55aa26336a32dd1cf6f0176`

### 0065cc40 — Lire l’octet de direction de case
- Rôle : Fournit la direction brute, sans sélectionner le voisin.
- Appelants : Via 00408779 à 0062585e et 0062586d dans le filtre de zone 006256a0.
- Entrées : ECX = case, aucun argument sur pile.
- Sorties : AL = octet +0x0d ; les 24 bits hauts de EAX sont conservés. RET simple.
- Effets : Aucune écriture ; la transformation éventuelle est effectuée chez l’appelant. Voir tools/tile_direction_write_x86.py.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_1eb19a49d79a17be31bfa5c9d52f06b33aa587e5167084c592cdbf291be9e7e9`

### 0067eca0 — Tester les drapeaux d’une case par masque de 16 bits
- Rôle : Renvoie 1 si au moins un bit commun existe entre le mot à ECX+0x0e et le masque fourni ; sinon renvoie 0.
- Appelants : Via 00408b2a, notamment 0065f874 et 0065fab2 : le masque 0x40 écarte la case en cas de résultat non nul. 0065f904 et 0065fb3d testent ensuite conditionnellement 0x20. La fonction ne fixe pas le sens métier de ces bits.
- Entrées : ECX pointe vers les données lues à +0x0e. Un argument sur pile ; seuls ses 16 bits de poids faible sont comparés.
- Sorties : EAX = 1 si ([ECX+0x0e] & masque16) != 0, sinon 0. RET 4 dépile l’argument.
- Effets : Lecture d’un WORD à ECX+0x0e et d’un WORD d’argument. Aucun stockage. Le résultat est normalisé à 0 ou 1.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_b4e03ddca1fa9698dec5d87155f637cc878048047c0857ac057d75d462a71160`

### 006a1c70 — Lire le numéro de l’écran actif
- Rôle : Renvoie l’identifiant de l’écran courant. Screen_Switch le stocke à 006a11e4 (docs/decompile/subsystem-gamescreen-runtime.md, Screen_Switch).
- Appelants : 00649450 appelle via 004055ec à 0064952f puis compare le résultat à 0x11 à 00649534.
- Entrées : Aucun argument. Lit la variable globale 00b8b91c.
- Sorties : Retourne le DWORD situé à 00b8b91c dans EAX.
- Effets : Aucune écriture observée.
- Inconnues : aucune
- État : understood ; revue : Astra
- Preuve : `ev_8aca6de0ecfaa8b1bbe4ed07cfc169b836411c88f5c334632395ce305cf430b3`

### 0071ba40 — Advisor_GetMaxQueuedCount
- Rôle : Lire la limite présumée de file du conseiller.
- Appelants : 00718b40 au site 00718d03
- Entrées : Identifiant DWORD empilé ; RET 4.
- Sorties : AL = octet +20h ou zéro.
- Effets : Table 009de020, pas 0x38, compte signé 009e7198. ID 0x285 ou compte non positif : repli. Arrêt immédiat au premier DWORD +0 égal à 2, avant comparaison de l’ID +4. Première égalité retenue. Aucune mutation. 
- Inconnues : Interprétation exacte de la limite et de la sentinelle.
- État : partial ; revue : Astra
- Preuve : `ev_efa485dc616a3d2baaae9f319836138520bb6e421b1f00eedbeca37efe15bda2`

### 0071bca0 — Advisor_GetResponseType
- Rôle : Lire le type de réponse du conseiller.
- Appelants : 00718820 au site 0071885e ; 00718990 au site 007189d6
- Entrées : Identifiant DWORD empilé ; RET 4.
- Sorties : EAX = DWORD +8 ou 10 au repli.
- Effets : Table 009de020, pas 0x38, compte signé 009e7198. ID 0x285 ou compte non positif : repli. Arrêt immédiat au premier DWORD +0 égal à 2, avant comparaison de l’ID +4. Première égalité retenue. Aucune mutation. 
- Inconnues : Interprétation des codes de réponse.
- État : partial ; revue : Astra
- Preuve : `ev_4d603a8dd77a74a0ab35d1df075dc2719201e6915d9d370e1442520870cacbb1`

### 0071c030 — Advisor_IsResponseType1
- Rôle : Tester le type 1 d’une réponse du conseiller.
- Appelants : 00718b40 au site 00718b84
- Entrées : Identifiant DWORD empilé ; RET 4.
- Sorties : AL = 1 si le DWORD +8 vaut exactement 1, sinon 0, y compris au repli.
- Effets : Table 009de020, pas 0x38, compte signé 009e7198. ID 0x285 ou compte non positif : repli. Arrêt immédiat au premier DWORD +0 égal à 2, avant comparaison de l’ID +4. Première égalité retenue. Aucune mutation. 
- Inconnues : Sens métier du type 1.
- État : partial ; revue : Astra
- Preuve : `ev_f95ae603df35f5bb5ef5592a94eb7acdeab8eeee2c31a72480c2d0c54a930f0f`

