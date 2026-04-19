# Jeu de Survie — Intelligence Artificielle Collaborative

> Projet Unity développé dans le cadre du cours d'Intelligence Artificielle  
> Groupe : Sophia, Elsa, Rayan, Mouhmed

---

## Description

Jeu de survie 3D développé sous **Unity** en **C#** dans lequel un personnage contrôlé par l'intelligence artificielle doit survivre seul dans un environnement hostile. Il récolte des ressources, construit des bâtiments et gère sa faim de façon entièrement autonome. À la fin de la phase de construction, un second personnage arrive. Les deux agents se rencontrent, discutent, et collaborent pour affronter des vagues de loups la nuit venue.

---

## Fonctionnalités

### Personnage IA Autonome
- Récolte automatique de bois et de pierres
- Gestion de la faim via la pêche et la cuisson du poisson
- Prise de décision autonome selon les besoins (construction, nourriture, combat)

### Système de Construction
- **Maison** — construite après récolte du bois requis
- **Feu de camp** — construit après récolte de bois et de pierres
- **Puits** — construction complémentaire dans l'environnement

### Cycle Jour / Nuit
- Rotation du soleil simulant le passage du temps
- Spawn automatique des loups à la tombée de la nuit

### Collaboration entre Agents
- Rencontre et dialogue entre les deux personnages
- Le joueur accepte ou refuse de collaborer
- Coordination des attaques contre les loups si collaboration acceptée

### Système de Combat
- IA des loups avec détection, poursuite et attaque
- Assignation automatique des cibles entre les combattants
- Message de victoire quand tous les loups sont éliminés

### Interface Utilisateur
- Barre de faim du joueur
- Compteurs de bois et de pierres collectés
- Barres de vie des personnages en World Space
- Message de victoire en fin de combat

---

## Structure du Projet

```
Assets/
├── Scripts/
│   ├── AutoTreeChopper.cs          # IA autonome — récolte, pêche, construction
│   ├── AgentSocialAI.cs            # Comportements sociaux des agents
│   ├── CoopHousePlanner.cs         # Coordination de la construction coopérative
│   ├── CollaborativeFightAI.cs     # Coordination du combat collaboratif
│   ├── FighterAI.cs                # Comportement de combat individuel
│   ├── WolfAI.cs                   # Intelligence artificielle des loups
│   ├── WolfHealth.cs               # Système de vie des loups
│   ├── WolfSpawner.cs              # Spawn des loups la nuit
│   ├── CharacterHealth.cs          # Système de vie des personnages
│   ├── CompanionNPC.cs             # Gestion du second personnage
│   ├── DayNightCycle.cs            # Cycle jour/nuit
│   ├── FishSwim.cs                 # Comportement des poissons
│   ├── HealthBarUI.cs              # Barre de vie du joueur
│   ├── EnemyHealthBarUI.cs         # Barre de vie des ennemis
│   ├── TreeCounterUI.cs            # Compteur de bois
│   └── TreeHealth.cs               # Système de vie des arbres
│
├── StarterAssets/
│   └── ThirdPersonController/
│       └── Scripts/
│           └── ThirdPersonController.cs   # Contrôleur principal du personnage
│
└── StarterAssets/ThirdPersonController/Character/Animations/
    └── StarterAssetsThirdPerson.controller  # Animator Controller
```

---

## Installation

### Prérequis
- **Unity** version 2021.3 LTS ou supérieure
- Pipeline de rendu **HDRP** (High Definition Render Pipeline)
- Package **Input System** (nouveau système d'entrée Unity)
- Package **TextMesh Pro**

### Étapes

1. Cloner ou télécharger le projet
```bash
git clone https://github.com/votre-repo/jeu-survie-ia.git
```

2. Ouvrir Unity Hub → **Add project from disk** → sélectionner le dossier du projet

3. Ouvrir la scène principale :
```
Assets/StarterAssets/ThirdPersonController/Scenes/Playground.unity
```

4. Appuyer sur **Play** pour lancer le jeu

---

## Contrôles

| Touche | Action |
|--------|--------|
| `Z / Q / S / D` | Déplacer le personnage |
| `Shift` | Sprinter |
| `Espace` | Sauter |
| `Clic gauche` | Attaquer / Couper |
| `E` | Casser un rocher |
| `Y` | Activer / Désactiver l'IA autonome |

---

## Scripts Principaux

### `AutoTreeChopper.cs`
Cerveau de l'IA autonome. Gère une machine à états avec les phases suivantes :
- `Evaluating` — choix de la prochaine action
- `Moving` — déplacement vers une cible
- `Hitting` — récolte d'une ressource
- `GoingToFish` — phase de pêche
- `Building` — construction d'un bâtiment
- `Regrouping` — rendez-vous avec l'autre agent

### `CoopHousePlanner.cs`
Orchestre la collaboration entre les deux agents pour la construction. Gère les phases de rencontre, discussion et synchronisation des ressources.

### `CollaborativeFightAI.cs`
Coordonne le combat collaboratif. Assigne automatiquement les loups aux combattants selon un principe de couverture équitable.

### `WolfAI.cs`
Intelligence artificielle des loups avec trois états :
- `Idle` — en attente du signal de combat
- `Chase` — poursuite du personnage le plus proche
- `Attack` — attaque au corps à corps

### `DayNightCycle.cs`
Gère le cycle jour/nuit en faisant tourner la lumière directionnelle. Déclenche le spawn des loups au passage à la nuit.

---

## Bibliothèques Utilisées

| Bibliothèque | Utilisation |
|-------------|-------------|
| `UnityEngine` | Base Unity — physique, transforms, composants |
| `StarterAssets` | Contrôleur tiers personnage |
| `TMPro` | Textes UI (TextMesh Pro) |
| `UnityEngine.UI` | Sliders et images UI |
| `UnityEngine.InputSystem` | Gestion des inputs clavier/manette |
| `UnityEngine.Events` | Callbacks sur mort et dégâts |
| `System.Collections.Generic` | Listes et dictionnaires |

---

## Répartition des Tâches

| Membre | Tâches |
|--------|--------|
| **Sophia** | Collaboration entre agents, Mode nuit |
| **Elsa** | Construction maison, Feu de camp, Puits |
| **Rayan** | Combat contre les loups, Barre de vie |
| **Mouhmed** | Animations personnage, Pêche, Map |

---

## Améliorations Possibles

- [ ] Remplacer le `CharacterController` manuel par **NavMesh** pour une navigation plus fluide
- [ ] Ajouter un **HUD complet** avec minimap et indicateurs d'objectifs
- [ ] Effets de **particules** sur les constructions et les combats
- [ ] **Difficulté progressive** avec des vagues de loups croissantes
- [ ] Système de **sauvegarde** de la partie
- [ ] Mode **multijoueur** coopératif

---

## Aperçu

> Un personnage IA récolte seul ses ressources, construit sa maison, son feu et son puits.  
> La nuit tombe. Les loups arrivent.  
> Un second personnage surgit. Ensemble, ils survivent.

---

*Projet réalisé dans le cadre du cours d'Intelligence Artificielle — 2025/2026*
