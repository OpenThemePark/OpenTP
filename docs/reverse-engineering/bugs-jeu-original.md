# Theme Park Inc. — Bugs et anomalies du jeu original

Registre OpenTPI • Mise à jour du 20 décembre 2026 • Série 139

Ce registre sépare les erreurs vérifiées des comportements dont l’intention reste inconnue. Les preuves proviennent des données livrées et de l’exécution en émulation du code x86 de Game.exe. Aucun cas ci-dessous n’a encore été filmé ou tracé dans une partie interactive. Aucune correction n’a été appliquée.

## Textes courts pour la page finale

Ces formulations décrivent ce qui est établi. Les identifiants restent stables pour relier chaque texte à son test.

| ID | Sujet | Texte publiable |
|---|---|---|
| TPI-001 | Revente dans Science | Une lettre en trop dans le nom du taux de revente de troisième niveau fait échouer la lecture du fichier de groupe de Science. |
| TPI-002 | Conseiller | Une ligne sans nom dans la configuration du conseiller interrompt le chargement. Quatre priorités recalculées restent à zéro dans les sauvegardes testées. |
| TPI-003 | Voix du kiosque photo | Deux répliques portent la même référence. Quand le jeu cherche la référence 833, il choisit toujours la première des deux dans la table originale. |
| TPI-008 | Sauvegarde GMS | Sur sept sauvegardes testées, le chargeur signale un succès même si le fichier se termine juste avant les données des actions. |
| TPI-009 | Sauvegarde de plusieurs parcs | Le jeu peut signaler une réussite malgré le refus du fichier global ou des copies de parcs inactifs. Son résultat suit uniquement celui du parc actif. |
| TPI-010 | Chargement du parc | Si la lecture échoue, même après un rejet de version, le chargeur tente de remplacer le parc demandé par le fichier de reprise de son thème. |
| TPI-011 | Énergie du personnel | Sauvegarder puis recharger peut faire perdre une fraction d’énergie. Près du seuil de fatigue, un mécanicien peut partir se reposer plus tôt. |
| TPI-012 | Circuit Arabian | Après nettoyage du circuit, une relecture intermédiaire peut laisser un total de 1 sans lien. Ce seul écart fait quitter la file au visiteur synthétique. |
| TPI-013 | Courrier après reprise | Dans le parc testé, recharger oublie l’année cible du courrier. Le calendrier choisit alors une lettre plus tôt et modifie les tirages suivants. |
| TPI-014 | King Tut à confirmer | En émulation, un visiteur évacué avant de prendre place paie 20. Aucun remboursement observé pendant la fenêtre étudiée. |
| TPI-015 | Conversion en file à confirmer | Sur neuf chemins, un budget inférieur au prix de la file laisse une case vide sans débit. Le retrait survit à la relecture du monde. |

Les cas TPI-004 à TPI-007, TPI-014 et TPI-015 restent à vérifier avant de les présenter au public comme des bugs. Le mot « corrigé » sera réservé à une version d’OpenTPI dont le test de régression a réussi.

## Anomalies vérifiées

### TPI-001 — Une lettre de trop dans le taux de revente

**Source.** Ligne 85 de `OGData/Data/levels/science/features/Features.sam`. Le jeu contient `Upgrades[2].ScrapValueYePar1 65`. La clé reconnue est `Upgrades[2].ScrapValueYear1`. Le P supplémentaire suffit à provoquer le rejet.

**Effet mesuré.** Avec le groupe original puis la fiche du distributeur ATM, le lecteur renvoie zéro après une lecture. Le compteur du catalogue passe de 0 à 1, avec un identifiant nul. Retirer le P dans une copie en mémoire donne deux lectures, un retour de 1 et l’identifiant 103. La lecture des fiches individuelles reste possible dans un autre parcours. Aucune perte d’argent précise n’est démontrée pour le joueur.

**À quoi sert le champ.** Dans le calcul ordinaire, le niveau de l’objet et son âge sélectionnent un pourcentage du coût de base. Les valeurs écrites dans ce groupe sont les suivantes. La valeur de 65 est celle de la ligne fautive, avant interprétation.

| Niveau | 0 à 364 jours | 365 à 729 jours | 730 à 1 094 jours | À partir de 1 095 jours |
|---|---:|---:|---:|---:|
| 0 | 50 % | 30 % | 20 % | 10 % |
| 1 | 60 % | 40 % | 30 % | 15 % |
| 2 | 65 % | 45 % | 35 % | 20 % |

Sur un objet témoin distinct de coût 1 800 au niveau 0, le remboursement vaut 900 à 30 jours et 540 à 365 jours. Avant 30 jours, une somme d’historique nulle et un taux de première année positif au niveau 0 permettent de récupérer 100 %. L’état 4 et certains scripts suivent des règles particulières. Les 20 fiches individuelles de Science étudiées en série 7 n’ont fourni aucune instance observée au niveau 2.

**Correction envisagée.** Reconnaître la graphie fautive à l’import de ce groupe et préserver les originaux. Tester le chargement complet, l’identifiant 103, les seuils de 30, 365, 730 et 1 095 jours et le calcul des trois niveaux. Vérifier séparément le comportement d’un fichier inconnu.

**Preuves.** 0043D580, 005E75F0, 005E7890 et 005DE82E. Dossiers `catalogue7`, `catalogue27/sources.tsv`, `economie13/seuils.tsv` et `economie13/objets.tsv`. Le taux et le crédit ont été contrôlés séparément de la suppression effective de l’objet.

### TPI-002 — Une ligne interrompt la lecture des priorités du conseiller

**Source.** À la ligne 407 de `OGData/Data/Advisor/Advisor.sam`, la ligne réduite à `.Score 35` ne nomme aucune rubrique. La lecture s’arrête avant plusieurs paramètres.

**Effet mesuré.** Les demandes 483, 527, 512 et 293 passent les conditions de sélection mais leur priorité recalculée vaut zéro. En commentant seulement la ligne 407 dans une copie en mémoire, on retrouve respectivement 400, 400, 100 et 150, en accord avec les files enregistrées. Cela ne prouve pas que le conseiller reste silencieux en permanence.

**Kiosques photo.** Le paramètre de la ligne 902 à +0x8D8 vaut zéro après le chargement original. Avec une valeur injectée de 100 et les conditions requises, 6 essais sur 288 donnent 100. Ce test isolé ne démontre pas une prise de parole. Voir `photo93/conditions.tsv`.

**Correction envisagée.** Tester la poursuite du chargement après cette ligne et vérifier les quatre priorités. Le nom manquant reste inconnu. Ne pas attribuer arbitrairement les 35 points à une autre rubrique.

**Preuves.** 0071B6B0, 00727670 et 00723B60. Dossiers `services18` et `priorites19`, notamment `priorites19/paramètres.tsv`, `priorites19/conditions.tsv` et `priorites19/tours.tsv`.

### TPI-003 — Deux répliques pour la même référence

**Source.** Les entrées mémoire 814 et 815 de la table à 00BEF1F0 portent toutes deux la référence 833. Elles désignent SP_0953 et SP_0954, deux répliques du conseiller sur l’absence de kiosque photo.

**Effet mesuré.** La recherche prend la première correspondance, SP_0953, d’une durée de 8 573 ms. Inverser les entrées en mémoire fait sélectionner SP_0954, de 9 615 ms. La référence 834 est absente. Aucun autre chemin vers SP_0954 n’est exclu.

**Correction envisagée.** Vérifier les appelants et la référence attendue avant de modifier la table. Tester les deux répliques et vérifier que les références de WIntro restent inchangées. Affecter 834 à la seconde est une hypothèse.

**Preuves.** 00716230 et 00716280. Tables `choixvoix42/doublon.tsv` et `locuteurs42/references.tsv`. Les locuteurs proviennent du fichier de correspondance du projet.

### TPI-008 — Le chargeur peut accepter une sauvegarde GMS incomplète

**Observation en émulation.** Les treize sauvegardes GMS du corpus atteignent normalement 005BF470. Une coupure juste après DTOT empêche la lecture des actions. Remplacer le marqueur RAHS suivant par XXXX empêche aussi de passer à la suite. Les treize fichiers sont modifiés uniquement dans la mémoire du banc. Pour les sept missions non nulles, 0074D110 renvoie 1 dans les trois configurations. Les six missions zéro restent à 0 à cause de la lecture de mission décrite dans reprise39.

**Mécanisme.** Dès la première lecture incomplète, 00620E30 renvoie 1. En 00620A11, le répartiteur efface AL. L’échec de la comparaison de RAHS en 0074EC79 conduit également à un retour nul de 0074D840. Le chargeur extérieur poursuit la lecture de mission comme lors d’un chargement réussi. Un retour 1 ne garantit donc pas que toutes les données ont été restaurées.

**Portée.** Sur la copie de Miss01 85adba, 13 coupures en mémoire donnent le même succès extérieur. Avec 181 octets disponibles sur 182, la valeur de l’action devient FF000064h au lieu de 100. Le comportement ultérieur du parc et l’affichage du chargement restent inconnus. Aucun fichier du jeu n’a été altéré.

**Test à conserver.** Distinguer le retour interne, le retour du répartiteur et le résultat du chargeur. Vérifier la dernière section réellement atteinte, le cours et le nombre d’actions. Les résultats d’origine servent de témoins. Aucune correction n’a été apportée au jeu.

**Preuves.** actions96/variantes.tsv, actions96/troncature.tsv, actions96/courts.tsv et actions96/README.md. Rejouer les trois scripts depuis phase2.

### TPI-009 — Un refus de sauvegarde globale peut passer inaperçu

**Observation en émulation.** Sur 96 refus d’ouverture injectés en 007CFDF0, l’écrivain global 0074C8F0 renvoie zéro à chaque fois. Pourtant, le résultat de 00745720 vaut un dans les 48 cas où le dernier écrivain, celui du parc actif, est configuré pour réussir. Dans un banc distinct, les deux copies et les deux tentatives de secours échouent sans changer le résultat positif dans 30 essais.

**Mécanisme.** Le nom et le mode sont actualisés avant la tentative d’ouverture en 0074C997. L’appel suivant reprend donc le nom refusé comme origine des copies. Après une erreur en 00745AAE, le jeu essaie restart.TPWI en 00745BB3. Le résultat de 0043EE20, appelé en 00745CD8, détermine seul le retour de la routine.

**Portée.** Les tests imposent les réponses de l’ouverture, des copies et de l’écrivain du parc actif. Un ancien parc peut subsister ou un fichier de reprise peut être utilisé dans la copie en mémoire. Aucune perte réelle ni manifestation à l’écran en partie n’est établie. La divergence de Science n’est pas attribuée à cette anomalie.

**Test à conserver.** Distinguer une erreur du fichier global, un refus des copies, une tentative de reprise et une erreur du dernier écrivain. Vérifier également l’origine des copies lors de l’appel suivant.

**Preuves.** copie98/README.md, copie98/scenarios.tsv, copie98/operations.tsv, copie98/refus.tsv, copie98/appels.tsv et copie98/corpus.tsv.

### TPI-010 — Le chargement demande le remplacement d’un parc après un refus de version

**Observation en émulation.** Dans les trois thèmes, porter à 501 le premier entier du fichier test2.TPWS tout en conservant les autres octets provoque le code 9 du lecteur en mode 2. Le gestionnaire demande ensuite une copie de restart.TPWI sur le chemin demandé. Une lecture limitée à trois octets et un bloc BILZ absent donnent les codes 1 et 6, suivis du même appel.

**Mécanisme.** Après le retour nul de 0043F370, le site 007454FB transmet zéro comme dernier argument de CopyFileA. Le remplacement de la destination est autorisé. En 0074550F, le jeu relit cette destination même si la copie a échoué.

**Portée.** Le premier banc, en série 98, s’arrête au seuil de décompression. En série 99, trois parcours supplémentaires poursuivent la lecture jusqu’au retour de 007451E0. Les parcs de reprise Arabian, Science et Water sont décompressés et réactivés. EAX vaut 1 au retour. Le champ 00A0B7EC conserve la valeur 9 du premier rejet. Les 100 entités restaurées viennent des fichiers de reprise. Les chemins et les octets sont contrôlés, avec services de fichiers et affichage simulés. Le choix de Water est imposé sur un profil dont le fichier global désigne Arabian. Aucun écrasement sur disque ni affichage du dernier code d’erreur n’est établi. La version 501 reste un témoin synthétique.

**Test à conserver.** Distinguer une source absente, tronquée ou rejetée pour sa version. Suivre la demande de remplacement et le contenu du second flux, y compris si le service de copie refuse la demande.

**Preuves.** copie98/lecture.py, copie98/version.py, copie98/repli.tsv, copie98/versions.tsv, copie98/README.md, reprise99/bilans.tsv, reprise99/retours.tsv et reprise99/README.md.

## Comportements à confirmer en partie

### TPI-004 — Bellows peut se déclarer ouvert dans un parc fermé

Fermer Science puis annuler la maintenance de Bellows ouvre localement le manège. Au niveau initial 7, le mécanicien le referme avant sa prochaine mise à jour. S’il reçoit aussi une intervention sur Hover Bumpers, Bellows reste ouvert pendant les dix tours observés. Même résultat en imposant un niveau de 10 ou de 100. À la fin d’une réparation normale, le manège reste fermé si le parc est fermé.

**Test à conserver.** Reproduire les deux ordres de commande avec et sans mécanicien disponible. Contrôler l’admission, le paiement et le départ du manège. Aucune vente dans un parc fermé n’est établie ici.

**Preuves.** Science 271e96, objets 40, 42 et 37. 005E3400, 005DA280 et 005E4CB0. Tables `parc89/bilan.tsv` et `cycle90/etats.tsv`.

### TPI-005 — Un croisement dépend de l’ordre des segments

Sur deux segments synthétiques perpendiculaires de demi-largeurs 1 et 0,5, le test crée un lien dans l’ordre AB et aucun dans l’ordre BA lorsque l’écart vertical absolu est inférieur à 0,5. À 0,5, les deux ordres donnent un lien. La différence intervient avant l’inscription des voisins.

**Test à conserver.** Construire les mêmes segments dans les deux ordres, sur une attraction réelle. Vérifier si une différence de validation ou de collision est visible. L’asymétrie du calcul ne suffit pas à démontrer une collision manquée.

**Preuves.** 0047AE10 et 0047B600. Tables `geometrie/distances.tsv` et `geometrie/ordre.tsv`.

### TPI-006 — Une recherche peut aboutir sans débit cumulé

Dans 003d4c, le chercheur 57 apporte environ 0,85 point tous les six tours au projet 51. Le coût unitaire vaut 1. Le jeu tronque le produit à chaque cycle. Les 128 débits valent donc zéro, y compris au dernier cycle partiel. Le kiosque d’infos est débloqué au tour 5298. En parallèle, le projet 15 coûte 212 et le solde passe de 3 553 à 3 341.

**Comparaison.** Sur sept équipes et 544 cycles, 55 ou 57 seul coûte zéro, 56 seul coûte 85. Le duo 55 et 56 dépense 102 en 51 cycles et le trio 73 en 37 cycles pour le même projet. Ces débits excluent les salaires. Voir `cout93/equipes.tsv` et `cout93/cycles.tsv`.

**Test à conserver.** Reproduire les sept affectations en partie. Contrôler les autres dépenses en partie et décider si la troncature est une règle à conserver. Toute évolution toucherait l’équilibrage économique.

**Preuves.** 0061E980 et 0061FF80. Tables `projet92/projets.tsv`, `projet92/cycles.tsv`, `projet92/limites.tsv` et `projet92/messages.tsv`.

### TPI-007 — Une commande peut annuler la voix d’un autre panneau

Dans Science, le panneau programme 441 avec un délai de 3 000 ms. Envoyer la commande d’annulation pour 452 désarme aussi 441. En revanche, les deux demandes 512 déjà en file restent présentes. Annuler 512 efface ces deux demandes et désarme également 441.

**Test à conserver.** Vérifier si une succession normale de clics produit cette séquence et si le jeu entend annuler toute aide du panneau précédent. Tester 2 999, 3 000 et 3 001 ms. Une soumission en file ne garantit pas la lecture sonore.

**Preuves.** 00503AD0, 00503B40 et 00718190. Tables `panneau91/commandes.tsv` et `parole91/chaine.tsv`.

### TPI-011 — Le parc enregistré perd une fraction de l’énergie des employés

**Fait vérifié en émulation.** Dans 003d4c, au pas 801 du scénario de formation, treize des quatorze employés retrouvent une énergie inférieure à celle observée juste avant écriture. Les salaires sont inchangés. Le corps commun 006267C0 convertit trois valeurs flottantes à l’écriture. Une fraction injectée directement dans le flux reste lisible. Le rédacteur ne modifie pas l’énergie de l’instance active.

**Effet isolé.** Dans Science 271e96, avec l’énergie initiale du mécanicien 42 imposée à 7, un cycle au tour 4 814 donne 1,539262 à la fin de la réparation au lieu de 2,155420. L’employé part vers la salle 44. Tronquer uniquement l’énergie reproduit le départ. Remettre sa valeur après lecture l’empêche. Sur l’énergie naturelle de 70, même 62 cycles ne provoquent pas ce départ dans la fenêtre étudiée.

**Jardinier 85 dans Arabian.** Au pas 801, l’écriture seule conserve environ 40,516045 en mémoire. La reprise donne 40. Au pas 977, les coordonnées du jardinier diffèrent. Restaurer uniquement ses bits d’énergie au pas 801 rétablit la branche de recherche de travail en 005D2ABE et la graine finale du pas 977. Restaurer seulement les treize autres énergies maintient le passage en 005D2AB5. Ces quatre variantes partagent la même reprise et le même octet météo. Ce contrôle ne suppose pas de lecture directe de l’énergie par le test d’arrivée.

**Portée.** Pour le mécanicien 42, la décision repose sur un seuil approché artificiellement. Pour le jardinier 85, la fraction provient du parcours émulé. La perte de précision existe sur des états issus du jeu. L’intention du format et la fréquence du changement de décision en partie sont inconnues.

**Test à conserver.** Comparer le parcours continu, l’écriture seule, la relecture, la troncature seule et la relecture avec énergie rétablie. Contrôler le tour de fin, l’état, l’énergie et la salle de repos.

**Preuves.** formation100/equipe.tsv, formation100/quantification.tsv, mission100/energie.tsv, mission100/isolation.tsv, agent103/jardin.tsv, agent103/ecarts.tsv et agent103/README.md.

**Conséquence observée en Arabian, série 116.** Au pas 19 424, l’énergie de l’employé 112 passe de 2,958843 à 2 lors de la sauvegarde. Au pas 19 481, sa reprise donne 1,599236 contre 2,558080 avec la fraction rétablie. Le test en 0062BCA1 fait basculer le repos et modifie l’ordre des tirages à partir du rang 208. Au pas 19 569, le visiteur 143 réarme son piège dans la reprise brute, mais pas lorsque seule cette fraction est rétablie. Les quatorze corrections individuelles et leurs inverses isolent 112. La météo peut aussi modifier la séquence indépendamment. Voir ecarts116/energie.tsv, ecarts116/essais.tsv, ecarts116/seuil.tsv et ecarts116/bifurcation.tsv. Ces résultats portent sur le scénario émulé.

### TPI-012 — Le total du circuit apcoast dépasse les références retrouvées

**Observation.** La section EMAK du parc Arabian de secours restaure un lien de 2 vers 0 et un total de 2. Le rédacteur omet les listes ordinaires des points de station marqués 10h. Trois répartitions distinctes donnent les mêmes 268 octets. On ignore laquelle précédait la sauvegarde.

**Déclenchement.** Après la première reconstruction, sélectionner apcoast par 0046EF00, demander le mode 1 par 00489940 et viser la case 74,28 du dernier point. Sur le fragment de boucle testé, 0047AB81 décrémente le total de 2 à 1. Les deux ajouts en 0047B1C5 et 0047B204 le portent à 3 pour deux références observées. Les répétitions ne le font plus monter. La case vide 75,28 donne un total de 1 sans référence dans la prévisualisation.

**Portée.** Les paramètres de l’attraction, les modèles et le terrain viennent des données du jeu. Le curseur et l’entrée dans le fragment sont préparés. Le passage normal des modes 10 et 21 sans édition laisse le total à 2. La série 102 réactive 00475090 avec le repère du pylône. La source a cinq points et 64 échantillons, le dernier point de station étant reconstruit sans bloc propre.

**Persistance.** Après pose sur 74,28, deux liens et total 3 sont observés avant écriture. La relecture des 268 octets suivie du recalcul laisse le lien 2 vers 0 et le total 3 avec statut 5. Deux cycles reproduisent le flux initial après recalcul. Sur 75,28, les 306 octets conduisent à trois liens et un total de 5, statut 7. Après abandon sur les deux cases, les 266 octets donnent zéro lien et total 1.

**Effet mesuré.** Sur 74,28 après pose, changer seulement le total de 3 à 0 fait passer 00485BB0 de 0 à 1 malgré le lien restant. La série 103 donne le même refus pour 1, 2 et 3 au statut 5. À zéro et avec les autres préconditions satisfaites, 005022A0 donne 0 au lieu de 31. Le visiteur synthétique seul en file passe de 14 à 6 avec la pensée 13 dans les cas de refus. Après abandon au statut 7, le refus persiste même à zéro. Aucun refus imputable au seul surplus dans ces deux cas. La portée en partie reste inconnue. Le service graphique du nouveau pylône est simulé. La branche de sortie forcée sur station déjà marquée est un contrôle distinct.

**Contre-épreuve sur une seule source.** Dans test2.TPWS (052ad850), la pose en 74,28 donne initialement deux références et un total de 2. Retirer les références via 0048E780 puis relire laisse un total nul. Insérer une relecture avant le même nettoyage ne conserve que la référence de 2 vers 0, mais le total demeure 2. Son retrait laisse 1. Les deux flux de 266 octets ne diffèrent qu’à l’octet 44, sans écriture artificielle du compteur.

**Conséquence isolée.** Après la lecture finale, les deux circuits sont au statut 5, hors sélection, sans lien. Le test 00485BB0 accepte le premier et refuse le second. Le visiteur synthétique seul en file reste en état 14 pour le premier. Pour le second il quitte la file, reçoit la pensée 13 et passe à l’état 6. Les deux anciens témoins de la série 103 ne permettaient pas cette conclusion. Le nettoyage est appelé directement dans le témoin principal. Le passage par 005E4790 exige une liaison préparée. La fréquence et le déclenchement dans une partie normale restent inconnus.

**Liaison native de la série 105.** Sur les deux sources, les trois premiers appels du planificateur conservent la demande. Au quatrième, la commande 64 du contexte 4 charge EventMap et crée la clé 19. Le traitement de l’attraction retrouve alors le contexte et nettoie sans injection de la liaison. Sans fichier ou sans demande, le nettoyage ne se produit pas. Avec le filtre du panneau actif, le monde ignore l’attraction. Après le fragment de désactivation, le parcours observé jusqu’à 00649693 atteint l’attraction parmi 31 entités. Ces tests n’établissent pas la cadence depuis une action réelle du joueur. Sur test2, cette séquence sans relecture intermédiaire donne le témoin sans surplus.

**Test à conserver.** Comparer avant et après relecture intermédiaire le nettoyage, le seul octet différent et le résultat du même pas de file. Comparer la première visite, les passages répétés, l’aperçu sur une case voisine et la sortie de l’outil. Relever les listes et le total séparément.

**Preuves.** circuit100/encodage.tsv, station101/passages.tsv, station101/compteur.tsv, station101/README.md, sortie102/etats.tsv, sortie102/flux.tsv, sortie102/acces.tsv, sortie102/README.md, conditions103/tests.tsv, conditions103/file.tsv, conditions103/README.md, statut104/etats.tsv, statut104/flux.tsv, statut104/file.tsv, statut104/README.md, liaison105/tours.tsv, liaison105/monde.tsv, liaison105/README.md, cadence106/resultats.tsv, cadence106/fenetres.tsv et cadence106/README.md.

**Ordre des entités, série 106.** Dans le fragment de boucle 006A4FD0 à 006A50FB exclu, le huitième pas déclenche le tour du monde. Si apcoast passe avant le visiteur synthétique, le nettoyage précède la décision. Le témoin reste en état 14 avec la cible 17. Après relecture, le total résiduel de 1 accompagne la pensée 13, l’état 6 et la perte de cible. Si le visiteur passe avant apcoast, les deux parcours provoquent le retrait. Le découpage en sept pas puis un donne le même résultat que huit pas ensemble. Pose et resélection préparées, fréquence en partie inconnue.

**Commande de pose, série 107.** Sur la case 74,28, le mode local 1 et l’outil 21 conduisent de 00660560 à la pose par 00474B60. Les outils 0 et 22 gardent l’aperçu. Le bloc de 268 octets est identique à celui des essais précédents. Les huit contrôles reproduisent les quatre paires de blocs finaux qui diffèrent à l’octet 44. La sélection du numéro d’outil et la clôture du calcul graphique restent préparées. Voir pose107/README.md, pose107/outils.tsv, pose107/decisions.tsv et pose107/blocs.tsv.

### TPI-013 — Le calendrier oublie la prochaine échéance du courrier

**Observation en émulation.** Dans Arabian 003d4c au pas 19 424, l’année courante vaut 3 et l’année cible 4. Le bloc de 34 octets produit par 00622970 conserve l’année courante, le jour et le nombre d’envois. Il omet l’année cible à +140h, le jour cible à +148h et deux rangs. Les mutations unitaires distinguent l’absence du champ de sa remise à zéro lors de l’initialisation. Sur le parcours rechargé, l’année cible est zéro.

**Effet isolé.** La mise à jour du pas 19 745 déclenche trois appels locaux supplémentaires. La sélection modifie la date future sans envoi à ce pas. Sur le profil où météo, énergies, graine locale et ordre des références ont déjà été rapprochés, remettre uniquement l’année cible à 4 reproduit les 11 686 tirages du monde et 219 locaux du témoin d’écriture pendant 3 105 pas. La première différence du flux du monde sans cette intervention apparaît au pas 21 425. Restaurer la seule graine après les trois appels préserve la nouvelle échéance tout en rétablissant la suite des tirages.

**Portée.** Le témoin écrit la sauvegarde et continue sans la relire. Le parcours continu sans écriture diffère lui aussi. Une empreinte d’objets reste différente après rétablissement de l’année. Aucun envoi en double ni perte définitive de lettre démontré.

**Test à conserver.** Contrôler les échéances et les deux flux de tirages avant et après relecture. Comparer les variantes annee, tard, retire, graine et inverse de courrier119. Voir transfert.tsv, trace.tsv, tirages.tsv et croisements.tsv dans ce banc.

**Série 120.** Depuis Arabian au pas 19 424, la continuation et l’écriture délivrent la lettre 131 au jour 126 de l’année 4. La reprise alignée délivre la lettre 120 au jour 253. Rétablir seulement l’année cible donne la lettre 133 au jour 73. Rétablir rang, année et jour redonne la lettre 131 au jour 126. Les historiques de poids affectent encore la sélection suivante. Les deux modes du banc echeance120 contrôlent ces identifiants et dates. Ils ne prouvent ni l’égalité des corps bruts ni une partie continue à fréquence normale.

**Série 121.** Une fois la lettre 131 et sa date rétablies, l’écart du corps est isolé à +E1Ch. La relecture renumérote les neuf fiches du bloc. Rétablir le compteur suivant à 10 au lieu de 9 rend les 3 616 octets identiques. La série intervient dans le marquage associé à l’identifiant. Une fiche marquée reste chaînée mais sort de l’écriture suivante, diminuée de 3 628 octets. Aucun nouvel effet visible sur le texte établi. Avec la seule année rétablie, le parc délivre 133 le jour 73 et le calendrier isolé délivre 132 le jour 292. Voir lettres121.

**Série 122.** La lettre 131 marquée lue conserve cet état pendant deux relectures successives. Après confirmation de suppression, elle disparaît du flux du monde. Dans les deux cas, quatre lettres restent non lues. Sans entretien préalable, un compteur encore ancien se corrige à la lecture. Cette persistance des fiches se distingue de la perte de la prochaine échéance. Voir boite122, 17 parcours et 51 flux du monde.

### TPI-014 — Un visiteur de King Tut paie après évacuation avant la montée

**Observation à confirmer en partie.** Dans le banc king119, le visiteur 90 rejoint le tampon de l’attraction 36 au pas 809. Une demande d’entretien par 005E3400 est provoquée avant le premier appel de station. En 817, le changement de mode transfère le visiteur vers la sortie. Au pas 849 le solde passe de 470 à 450, les dépenses de 31 à 51, la caisse de 3 984 à 4 004 et les recettes des attractions de 410 à 430.

**Portée.** Le témoin sans trajet ne met pas à jour les trains. La fermeture est déclenchée par le banc. Sur 795 observations jusqu’au pas 7 161, aucune attribution de siège ni écriture de remboursement relevée pour cette opération. Deux autres débits correspondent à d’autres objets. Le témoin avec voyage et train partiellement simulé paie au pas 6 801. Cette comparaison ne prouve pas qu’un joueur peut provoquer la même séquence.

**Test à conserver.** Reproduire avec toutes les stations actives et comparer les demandes avant et après la prise de siège. Contrôler la file, les tampons, l’identité du passager et les quatre valeurs financières. Voir king119/sans_trajet.tsv, portefeuille.tsv, transfert.tsv, bornes.tsv et caisse.tsv.

**Série 120.** Avec les quatre trains et une demande naturelle d’entretien, le visiteur 133 de King Tut paie 20 sans siège au pas 2 169 à 248 ms et au pas 2 177 à 744 ms. Aucun crédit compensatoire avant la dernière observation de la même identité en 6 513 dans le parcours long à 248 ms. À 496 ms, les trois visiteurs voyagent et règlent après le retour du quatrième train. À cadence fixe, avancer la demande de juste après 2 137 à juste après 2 129 reproduit le débit sans siège. Voir evacuation120. La cadence en jeu reste à confirmer.

**Série 121.** Le fragment d’ordonnanceur rattrape plusieurs pas de 31 ms avant une seule mise à jour des stations. À partir du même état en 2 133, un intervalle de 341 ms laisse 133 prendre place en 2 144. Avec 372 ms, le script transfère 133 en 2 145 avant le passage en station. Le visiteur paie en 2 177 et son solde passe de 503 à 483. Un appel annexe du fragment a été écarté après deux lectures à une adresse basse. Les durées sont imposées et ne constituent pas une mesure de fréquence en partie. Voir cadence121.

**Série 122.** Avec les deux files d’interface initialisées, les 1 422 tours de limite363 et limite364 ne diffèrent dans les temps fournis qu’au tour 1 326. À 41 655 ms, onze pas précèdent la station et 133 réserve en 2144. À 41 656 ms, douze pas précèdent la station, le transfert survient en 2145 et 133 paie 20 en 2177 sans réservation observée. Le temps fourni redevient identique au tour suivant. Voir rythme122. Sur un autre banc, la restauration artificielle des cases et de la marque 68 donne un débit en 2153. Voir secteurs122. La fréquence en partie reste inconnue.

**Série 123.** Au rythme de 496 ms, le mécanicien 86 réserve King Tut au pas 2121, avant la demande et la fermeture. Le visiteur 133 passe en sortie en 2129 et paie 20 en 2169 sans place observée. Le niveau d’entretien immédiatement inférieur à 10 reproduit la demande. À 10 elle disparaît. Annuler le premier choix laisse 104 intervenir en 2137 sans débit observé jusqu’en 2233. La fin de réparation est confirmée avec minuterie raccourcie uniquement. Voir service123.

Après relecture de carte au pas 801, présenter 71 au lieu de 70 à la seule lecture du visiteur 93 au pas 825 donne à 133 une réservation en 2134 au lieu d’un débit de 20 en 2153. L’état intermédiaire qui transmet cet effet reste à identifier. Les observations de retour123 sont expérimentales. Les quatorze parcours de secteurs122 ont aussi été reproduits avec le traitement d’interface dans parcours123.

**Série 124.** Le règlement sans place observée a une conséquence mesurable sur les statistiques de King Tut. Au pas 2169 à 496 ms, le solde de 133 passe de 503 à 483 et ses dépenses de 71 à 91. La variation de bonheur vaut 15 malgré le plafond à 100 depuis 86. Le jeu inscrit une entrée, un usage et un bon avis. La clôture du pas 2233 les archive ensemble. Le calcul original du panneau donne 100 % de bons avis sur un jour et 25 % sur trente jours. Sur trente jours, l’indice vaut 44, contre 38 après suppression du seul bon avis et 34 sans les trois incréments. Supprimer le seul usage ramène sa part à 75 % sans modifier l’indice. Voir journal124 et empreinte124. À 744 ms la mesure se termine en 2225, avant cette clôture.

La réparation atteint son terme en 2737, après le règlement. L’ajout contrôlé du modèle 3101 au catalogue du banc et des noms français permet de franchir 2537. Le mécanicien 86 est libéré et King Tut reste ouvert jusqu’au dernier relevé en 3001. La lacune initiale du catalogue appartient au banc. Voir reparation124. Ces observations en émulation ne mesurent ni fréquence en partie ni rendu à l’écran.


**Série 125.** Quatre sauvegardes aux pas 2153, 2169, 2217 et 2233. Les 5263 octets utiles des historiques de King Tut sont retrouvés sans différence à la relecture. Après le règlement, reprendre en 2169 ou 2217 donne une seule entrée, un usage et un bon avis en case 26 au pas 2233. L’indice passe de 34 à 44, sans nouveau débit observé. Reprendre en 2233 conserve 44. Voir memoire125 et format125.

Avant le règlement, en 2153, 133 figure dans le tampon de sortie. L’écriture des sept sections le laisse en place, mais la reconstruction préparée avec le circuit initial le retire. Au cours des huit lots suivants, 133 reste en état 20 à 503. Le remettre uniquement en sortie rétablit le débit au pas 2169. Dans station125 les onze modifications de file laissent le bloc EMAK identique, contrairement aux 24 modifications de siège ou de réservation. Une reprise complète peut comporter un autre traitement des voyageurs. Aucun nouveau défaut de sauvegarde en partie n’est établi.


**Série 126.** À 2153, la remise en place des quatre occupants et des deux réservations de King Tut ne suffit pas à rétablir la sortie de 133. Les six préfixes EMAK produits avec les segments reconstitués correspondent aux 1 176 octets attendus. La lecture de cette scène reste partielle. Aucun débit supplémentaire dans les reprises sans intervention. Forcer la réinscription en sortie après règlement crée un second paiement. C’est un témoin artificiel. Voir parcours126 et integral126.

Dans rappel126, les sept chargements testés ne passent pas par 00478090. Sur Science, l’appel manuel après chargement offre huit visiteurs à l’entrée et écarte les treize déjà placés. Sur Arabian à 2153, le même appel manuel avec les trains courants réinscrit seulement 133 à l’entrée. Aucun rétablissement automatique de la sortie démontré.


**Série 127.** Sur King Tut, l’attribution de la réparation dépend de l’instant de sauvegarde. Au départ 2105, l’énergie de 86 passe de 2,546382 à 2. Au pas 2121, le premier seuil envoie 86 au repos. La réservation de 104 est visible au relevé 2137. À 2777, 104 répare encore avec 31 unités restantes. Aux trois départs après réservation par 86, l’appel final se produit en 2737 comme en continu. Les deux contrôles de seuil sont des interventions en registre. La graine locale et les autres états du banc diffèrent aussi de la continuation. Voir agents127.

Les cinq chargements avec grille préparée de chargement127 restituent les 8 160 mots de terrain avant la projection des chemins. Le résultat concorde sur les 40 800 mots. Ce contrôle ne rétablit pas les files manquantes de la scène de série 126 et ne mesure aucune nouvelle transaction.


**Série 128.** Au départ 2105, 104 réserve King Tut au pas 2137, arrive en 2713 et termine au quarantième appel en 3033. Le manège reste ouvert au dernier relevé 3081. Le retard par rapport à la branche de 86 atteint 296 pas. L’écriture de l’énergie tronque la fraction et conserve huit bits. Le trajet est transféré avant son recalcul. Suspendre ce recalcul pour 86 laisse le premier flux intact dans les quatre scènes. Les secondes écritures diffèrent de 23, 18, 23 et 23 octets. Quatre marques par scène restent sans attribution.

Dans le bloc mixte de deux circuits, les 115 lectures atteignent la fin, les sept trains et les 25 voitures sont présents. Les six réémissions se stabilisent au deuxième cycle. Les 360 observations de 133 concordent avec la série 126, avec un débit uniquement après réinsertion en sortie dans ces essais. La reconstruction contrôlée de la marche et le second circuit immobilisé limitent la portée de cette comparaison. Aucun lien causal établi entre les cinq octets modifiés et le paiement.

**Série 129.** Les quatre marques de trajet de la série 128 sont attribuées aux visiteurs 81, 70, 45 et 38. Au chargement, le recalcul les remplace dans les quatre reprises. La recherche de 74 échoue et sa marque est conservée. Modifier uniquement les quatre valeurs ne change pas les déplacements relevés dans les 128 pas. Aucun lien démontré avec la sélection du mécanicien.

Les 131 instances Arabian et les 29 retours du résolveur sont présents avant le mouvement isolé de King Tut. Les quatre trains avancent et leurs listes de voitures restent identiques. Les files restent vides sur ce périmètre, y compris au départ 2153. La matrice du premier pylône est fournie, le rendu et la boucle économique ne sont pas exécutés intégralement. Cet essai ne mesure aucun nouveau débit et ne conclut pas sur le rétablissement des files par le chargement complet.

**Série 130.** Les deux maillages Arabian sont reconstruits au premier passage de la boucle, avec profils SAM et matrices de fermeture issues des pylônes en pose locale. Sur les 19 branches, 152 retours de 00475900 et 2 432 passages par 006A5057 sont contrôlés. Les six passages de 00478090 correspondent aux six appels imposés. Dans les trois reprises après paiement, réinsérer artificiellement 133 en sortie provoque un nouveau débit de 20. Ce résultat décrit la contre-épreuve et ne démontre aucun double débit spontané.

Le quatrième train traite les réservations de 122 et 93 par 0047D260. Au départ 2153 le transfert aux places occupées est observé en 2265, en 2281 si cet appel est omis une fois et jamais dans le périmètre des huit appels omis. Ni 133 ni sa file ne sont rétablis par ce transfert. Le chargement initial reste composite. Les matrices des pylônes intermédiaires, le gestionnaire de vues, le clonage de maillages et plusieurs paramètres de marche sont contrôlés.

**Série 131.** À 1945, 133 figure dans la file d’entrée avant écriture. À 2137 et 2153 il figure en sortie. Après lecture des sections assemblées et réactivation, les deux files sont vides aux trois départs et son état 20 à 503 persiste. Au départ 2153 deux témoins placent 133 avant EMAK, l’un en entrée et l’autre en sortie. Ils sont préservés jusqu’au retour au lanceur. La lecture observée conserve donc une inscription préexistante. Les deux écritures de 0047D63A modifient le champ +8 des entrées, sans modifier la longueur +12. Voir station131/bilan.tsv, ecritures.tsv et instantanes.tsv.

Cette expérience distingue le défaut de continuité possible et le paiement déjà documenté. La création complète depuis SYSG reste à vérifier. Les appels naturels issus de 004C3F53 ont un dernier argument nul dans la sonde, alors que le banc construit les circuits avec leur entité fournie avant EMAK. Les essais ne prouvent ni une suppression par le lecteur ni un nouveau défaut en partie.

**Série 132.** Correction de l’hypothèse de branche formulée en série 131. Le cinquième argument de 00476BE0, égal à 1, commande le passage par 00476C38. Le sixième vaut zéro et est écrit en 00476D09 dans le champ +40 décimal. Les deux créations depuis la lecture de SYSG vont jusqu’au retour. Les deux entités sont rattachées ensuite par 00476BC2 pendant la réactivation. Le bit 18 des modèles est fourni dans le banc.

Onze appels directs de 00475900 après le chargement atteignent 00475C12, avec 44 traitements de train. Les files vides le restent. Les deux témoins conservent 133 et aucune branche ne le place dans une voiture. À 2153, le premier appel seul ne débite rien. La suite de boucle de la série 130 et ce premier appel direct constituent deux expériences différentes. Les contrôles figurent dans sy132/liaisons.tsv, anneaux.tsv et passagers.tsv. La continuité en exécution interactive reste ouverte.

**Série 133.** Les vingt parcours relient désormais la création depuis SYSG, la lecture EMAK et la réactivation aux huit lots de simulation. Six départs sans inscription ne produisent aucun débit de 133. Dans les six témoins avec inscription de sortie imposée, il est débité de 20. Sur les trois départs après paiement, la nouvelle inscription est artificielle. Aucun double débit spontané établi.

À 2153, 0047C840 inscrit 133 avec une borne égale à la tête. Les 17 contrôles de 0047C5D0 retournent zéro. Si le banc efface la borne après deux refus, le retrait réussit à 2188 et le paiement suit à 2193. L’inscription libre par 0047C7B0 donne retrait et débit à 2169. Les relevés d’occupation et de réservation aux bornes des lots ne contiennent jamais 133. Voir liaison133/retraits.tsv, mouvements.tsv, places.tsv et debits.tsv. L’origine naturelle de l’inscription et les intervalles entre relevés restent à contrôler. Deux variantes d’interface échouent dans le banc et restent hors bilan.

**Série 134.** Le suivi continu des deux files et des 16 voitures confirme six débits sans inscription dans une voiture. Les 221 mots surveillés par parcours incluent les pointeurs dont les rôles sont échangés en station. Au départ aucun ne contient 133. Les six transferts écrivent le numéro en sortie par 0047CAE9 pendant la fermeture pour entretien. La borne +236 reste inchangée. Aucun appel de 0047C7B0 ni de 0047C840 dans la fenêtre.

Sur les deux copies du pas 2133, un intervalle de 363 ms entraîne une réservation dans la troisième voiture du train 4 au pas 2144. Le jeu échange les pointeurs au pas 2293 et 133 figure alors parmi les occupants. À 364 ms, 133 passe directement en sortie au pas 2145. Le solde baisse de 503 à 483 au pas 2177. À 2293 la permutation de la même voiture se fait avec deux tableaux vides. Les six reprises sans intervention n’inscrivent pas 133. Les six balayages manuels ne le rétablissent jamais en sortie. Voir flux134/ecritures.tsv et trajet134/etats.tsv. Résultat en émulation, dépendant des conditions du banc.

**Série 135.** Deux exécutions indépendantes concordent au pas 10501. À 364 ms le débit de 133 au pas 2177 reste unique, sans écriture de son identifiant dans les voitures. À 363 ms il occupe toujours la troisième voiture du train 4 et conserve 503. Le train avance lentement et son retour reste à observer. Dans les deux parcours, 90 passe en sortie au pas 8216 et paie 20 au pas suivant. Ces résultats prolongent les témoins en émulation. Ils ne déterminent pas le tarif final de 133 après son trajet à 363 ms.

**Série 136.** Le train 4 revient en 14750 dans les deux parcours. Avec l’intervalle de 363 ms, la sortie reçoit 122, 93 et 133. Les retraits suivent en 14753, 14761 et 14769. À ce dernier pas, le solde de 133 passe de 503 à 483 et ses dépenses de 71 à 91. Avec 364 ms, la sortie ne reçoit que 122 et 93 au retour. Le seul débit de 133 pour King Tut a eu lieu en 2177 sans place occupée. Au pas 15000, les soldes de 133 concordent. Les services rendus divergent. Deux exécutions indépendantes de chaque branche, avec suivi des pointeurs de sièges et des tampons, confirment ce constat dans le périmètre émulé.

**Série 137.** Du pas 15001 au pas 24001, aucun nouveau débit de 133 dans les deux parcours. Le train 3 libère six visiteurs en 21407. Les sondes de solde ne couvrent que 90, 93, 122 et 133. Elles ne permettent donc pas d’attribuer un paiement à chaque sortant. Dans la branche 364 ms, 154 réserve une place en 19889. La fermeture suivante trouve les files vides et préserve cette réservation. Au dernier pas, le compteur à neuf inclut 154 et huit personnes assises. Les 48 essais de transfert imposé distinguent un visiteur en file d’un visiteur ayant déjà réservé. Ils ne démontrent aucun nouveau débit indu.

**Série 138.** Deuxième visiteur touché dans Arabian. Avec l’intervalle de 364 ms, 154 entre en 11393. La fermeture en 12865 le laisse seul en attente. En 12873, 0047CAE9 le transfère directement vers la sortie. Il en est retiré 32 pas plus tard, comme 133 en 2177. En 12905, le solde de 154 passe de 557 à 537 puis ses dépenses de 86 à 106. Les mesures d’instructions et de bornes concordent. La reconstitution des 221 mots exclut toute place active pour 154 avant sa nouvelle entrée en 19889. La réservation du train 4 appartient à cette autre visite. Résultat émulé, sans validation en partie. Voir passage138, cycle138 et reglements138.

**Série 139.** Deux relectures de neuf variantes depuis le même état en 12864. Relever le niveau d’entretien à 100 évite la fermeture sur la fenêtre mesurée. 154 reste en file sans payer jusqu’en 12913. Changer le tarif courant à 7 avant le retrait laisse le débit à 20. Changer le prix mémorisé par le client à 7 avant la fermeture, juste avant le transfert, juste après ou avant le retrait produit chaque fois un débit de 7. Le prix mémorisé nul supprime les écritures monétaires. Lors de sa visite suivante, 154 passe de la réservation au siège en 27015. Il y reste jusqu’au dernier relevé en 40001, sans second débit de King Tut constaté. Voir transfert139, rotation139, depenses139 et bilan139. La reproduction reste limitée à l’émulation.

### TPI-015 — Un chemin disparaît quand la file dépasse le budget

**Observation à confirmer en partie.** Dans Arabian, sélectionner un des cinq manèges testés puis tracer une file en partant du chemin voisin de sa liaison. Sur les neuf départs, une caisse de 24 pour une file à 25 laisse la première case vide et le solde intact. Avec 25, la case devient une file et le solde passe à zéro. Le retrait persiste après relecture du monde et les témoins sans geste conservent le chemin.

**Cause mesurée.** En 0067CBF0, le jeu supprime le chemin avant de contrôler le tarif de file en 0067CC18. Après refus, il ne restitue pas le type précédent dans les scénarios mesurés. Les tarifs 25 et 75 donnent le même seuil relatif sur 72 essais. Voir prix121, entree121 et persiste121.

**Test à conserver.** Sur King Tut 36, partir de la case d’indice 4399 en base zéro, prolonger de deux cases vers la droite puis terminer le geste. Comparer les budgets 24 et 25 et un témoin sans geste. Vérifier la disponibilité du bouton, le retrait affiché et la sauvegarde complète en partie. Le banc déclenche explicitement la sélection et l’activation de l’outil et simule le clavier au repos.

**Série 122.** Sur King Tut au pas 801, 24 ou 25 en caisse sans geste conservent les déplacements échantillonnés des quatre visiteurs. Après retrait de 4399, trois visiteurs ne rejoignent plus la station avant la fin du suivi en 2241, y compris après rétablissement du budget. La conversion réussie à 25 modifie elle aussi leur parcours. Le retrait laisse 26 octets différents sur huit cases et modifie la marque du secteur 68. Rétablir seulement 4399 ne restitue pas les trois réservations. Voir passage122, reprise122 et secteurs122. Le mode accéléré de circulation122 produit une branche distincte, exclue du constat en jeu. Les appels du panneau restent contrôlés et le geste physique reste à confirmer.

**Série 123.** Avec la case 4399 toujours retirée, le recalcul du visiteur 93 échoue en 825 et sa marque reste 1652. Après rechargement du retrait, seul 90 rejoint la station parmi les quatre visiteurs suivis. Le raccordement automatique du panneau a été observé pour quatre des six autres files testées après retrait de chemin. Ces parcours ne démontrent pas le geste physique de conversion sous le tarif. Voir decisions123, retour123 et automate123.

Le crédit de 300 de bascule122 est expliqué séparément. Le mode de préparation laisse deux coordonnées à zéro, le tracé traverse la caméra 67 et son retrait crédite le coût de 300 au taux de 100 %. Rétablir les deux mots de repos limite le tracé aux trois cases demandées. Voir retrait123. Aucun défaut supplémentaire déduit de ce témoin.

**Série 124.** Sur le retrait puis la relecture des sept sections, une seule valeur présentée à 93 au pas 825 modifie la distance à laquelle le mécanicien 104 le rencontre en 833. Le carré de la distance doit être strictement inférieur à 10404. Dans un parcours, six appels du générateur mondial passent de 865 à 873. Échanger uniquement sa graine à l’entrée de 95 en 865 inverse le résultat pour 133 dans les deux sens. Changer la seule première décision différente de 133 en 1169 ne reproduit pas cette inversion. Voir interaction124 pour les onze parcours. Cet effet en aval dépend de la scène et de l’ordre des appels.

Le gestionnaire de construction du karting et l’outil de file sont également testés directement. La préparation détache deux liaisons. Une extension coûte 25. Avec 24, des masques apparaissent sur des cases restées vides. Ce témoin distinct de la suppression du chemin 4399 ne prouve pas l’accès par une commande normale du joueur. Voir raccord124.


**Série 125.** Le geste et le témoin sans geste divergent sur le neuvième mMessage du conseiller, 164 contre 167. La graine locale est rétablie séparément par le banc. L’échanger reproduit les mesures de l’autre parcours dans les six essais appariés malgré le message distinct. Voir temoin125. Cela ne démontre pas la conservation de cette graine par une sauvegarde standard.

Le test de pose voisin est précisé dans terrain125. Le premier aperçu à 24 refuse une case à 25. Avec les cases préparées, le bouton puis les appels du panneau permettent d’isoler une dépense entre aperçu et validation. L’essai 20 utilise une dépense du jeu sur 7698 pour passer de 34 à 24. Le masque de 8082 passe à 17, celui de 7954 à 16 alors que son type reste zéro. La relecture garde ces valeurs. Deux tests de raccordement renvoient un, le test d’accès reste nul. Dans l’essai 21, réexécuter l’aperçu empêche cette écriture. Le cumul de coût demande un contrôle distinct par message 30. L’ordonnancement des appels et la levée de restrictions de case sont préparés. Aucun passage de visiteur sur cette liaison ni aucune séquence spontanée en partie ne sont démontrés.


**Série 126.** Le banc boucle126 reproduit un raccord sur case vide dans six essais sans forcer le cache ni injecter la dépense. La recherche débite 4 au pas 41 avant la livraison du relâchement. Le cache de 004D2390 reçoit X dans les deux mots. Si les coordonnées converties coïncident, le dernier aperçu peut rester celui du pas 1. Avec une caisse initiale de 28, le prix 25 devient inaccessible. Les masques deviennent 17 et 16 alors que le type de 7954 reste zéro. Les contrôles 25 et 26 inversent le résultat en modifiant seulement le second mot. Quatre poses payées sont distinguées des sept raccords à vide, dont un témoin forcé. La projection sur 7954, la levée du bit 40h et la caisse de départ sont préparées. Aucun accès de visiteur par ce raccord n’est établi.


**Série 127.** Le banc projection127 utilise les messages de souris et la projection du jeu. Sans injecter la case visée, les positions (350,350) et (350,351) donnent toutes deux 7954. Seule la première laisse le raccord à vide dans les deux essais appariés. La visée 7826 puis 7954 est également obtenue par déplacement sans clic. Les 21 essais donnent six raccords à vide sans intervention sur le cache, un avec modification du cache et deux poses payées. La caméra, le budget initial, la levée de la restriction de case et la cadence de projection restent fournis. Le préfixe 006A1BA0 s’arrête avant 006A1BF7. Aucun trajet par ce raccord ni aucune reproduction en partie interactive démontrés.


**Série 128.** La boucle de présentation atteint le retour du rappel de scène dans 313 passages. Les deux vues partagent la visée pour un même indice. Le raccord sans accès du karting 19 persiste avec deux vues. Dans les quatre essais croisés, la case reste 7954 et la liaison suit Y au pas 39. Trois essais courts isolent le focus, le rappel et le refus du slot. Textures et services graphiques simulés, sans mesure de fréquence réelle.

## Suivi des corrections

Les chemins de preuve sont relatifs à la racine de l’archive Validation-phase2.zip de la série 139. Pour chaque nouveau cas, conserver l’identifiant, la version du jeu, le scénario minimal, les valeurs avant et après, les adresses ou fichiers, la portée de la preuve et le test de régression. L’exécutable de référence porte l’empreinte SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Lors de l’implémentation, garder le résultat original comme témoin. Consigner séparément la décision, la différence volontaire avec l’original, la version corrigée et la référence du test. Une correction de l’outil d’analyse ou d’une attribution de locuteur dans OpenTPI ne constitue pas un bug du jeu original.
