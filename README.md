# Educational Trivia Game Web Platform 

## 1. Project Description

This project aims to create an educational game platform where players can choose different categories and compete against each other by answering trivia questions or solving problems within a time limit. It is not enough to choose a correct answer, but to arrive at the solution faster than your opponents. Players will compete for the top places on the leaderboard or participate in real-time duels with each other. Our goal is to create a platform that integrates education, game elements, and competition under a single app.

## 2. Value Proposition
BeveikZinojau turns passive studying into fast-paced, competitive gameplay. Unlike traditional quiz apps that only test accuracy, it rewards both speed and precision -challenging players to outthink and outpace opponents in real-time duels and timed trivia across multiple categories. By combining live leaderboards, head-to-head competition, and bite-sized problem solving in a single app, it makes mastering new topics genuinely addictive. Ands this is what sets BeveikZinojau apart.

Most educational apps struggle to keep learners engaged, while traditional games rarely build real-world knowledge. Our project bridges that gap by blending structured learning with high-stakes, real-time competition. Players can pick their favorite categories and race against the clock and each other, to solve problems and climb global leaderboards, transforming everyday practice into an active, social experience.

Overall, it's an all-in-one interactive trivia and learning platform that combines geography, history, mathematics, and language practice. With fully customizable difficulty settings, timed challenges, and localized content like Lithuanian history and accentuation, it adapts effortlessly to both classroom learning and competitive play. Moreover, its potential for broadening the scope of the subjects and improving the user experience has no doubts.

## 3. Promotional Video

To Be Recorded

## 3. User Flow

When entering the platform, the user can either sign in or sign up with a new account, after which they are redirected to the main page. There, the player can choose one of available categories - math, history, lithuanian language and geography. Every category has a distinct game mode with unique rules and questions. In order to start the game, the user may create their own room and share their code with other players or join an existing room. During the game's runtime, the user's goal is to collect as many points as possible by answering the questions quickly and accurately. At the end of the game the player sees their final score which will be saved and added to the leaderboard.

## 3. Available Categories

### 3.1. Geography

This game mode features 5 distinct question types:

1. Capitals

The user is provided with a country and 4 different capital variants to choose from.

2. Flags

The player gets shown an image of the flag and must choose which country it belongs to out of 4 possible answers.

3. Maps

The user is presented with an image of a map with country's contours highlighted. They must pick which country is shown on the map out of 4 possible choices.

4. Contours

The player gets a contour of the country and must guess which country is represented by it with 4 possible answer variants.

5. Neighbouring countries

The user is presented with a country and is asked to choose which other country has a border with it. Like with other types, it has 4 possible answers.

Additional features: The player/host can freely choose the amount of questions.

### 3.2. History

This game mode focuses on aligning history events according to the chronological timeline. It has 2 scopes - Lithuania and the World, as well as the option to choose the historical period: Antiquity, Middle Ages, Early Modernity and Modernity. The user can also choose the difficulty mode - Easy (4 events), Medium (6 events) and Hard (8 events).

### 3.3. Accentuation

This game mode helps players practice Lithuanian word stress. Each question shows a word without its stress mark. The player selects a letter and chooses a left, right, or circumflex stress mark; feedback shows the correct form and the word's accentuation rule. Players can choose one or more of five levels and set the number of questions. Each question has a 30-second time limit, with partial credit for selecting the correct letter but the wrong mark.

### 3.4. Mathematics

This game mode presents timed arithmetic questions for addition, subtraction, multiplication, and division. Players choose which operations to include and type each answer as an integer. Division questions are generated to have whole-number results. Time limits depend on the operation: 15 seconds for addition and subtraction, 20 seconds for multiplication, and 25 seconds for division. Players can also set the number of questions.

## 4. How To Run the App Locally

### 0. Prerequisites

These dependencies are required to run BeveikZinojau:

1. **Dotnet SDK**: 10.0.12
2. **React**: 19.2.8
3. **Dev dependencies:**
   - **eslint/js**: 9.39.5
   - **types/node**: 24.13.3
   - **types/react**: 19.2.18
   - **types/react-dom**: 19.2.7
   - **vitejs/plugin-react**: 6.1.1
   - **eslint**: 9.39.5
   - **eslint-plugin-react-hooks**: 7.1.1
   - **eslint-plugin-react-refresh**: 0.5.6
   - **globals**: 17.12.0
   - **typescript**: 6.0.2
   - **typescript-eslint**: 8.72.2
   - **vite**: 8.4.2

### 1. Cloning the repository

The first step you need to take in order to launch the app locally is to clone the repository. It can be done in a few ways:

#### 1. Git Bash

For this you need to have git bash installed. You can download it from the official website: https://git-scm.com/install.
Next, copy the repository's link in the Code -> HTTPS option and paste this command into your terminal:
```bash
git clone https://github.com/columbidae-code/PSI_project.git
```

It will be saved in your current terminal location. It can be changed with cd. If you want to go a folder back, you can write:

```bash
cd ..
```

Or if you want to use an absolute path:

a) In bash
```bash
cd /path/to/your folder
```

b) In Powershell
```powershell
cd C:/Users/Path/To/Your/Folder
```

#### 2. Github Desktop

For this method, you need to have the GitHub Desktop application installed and signed in to your account. You can clone a repository in a couple of ways:   
- From the website (Easiest): Navigate to the repository's main page on GitHub.com, click the green Code button, and click Open with GitHub Desktop. This will automatically launch the app and open the clone menu.
- From the app: Open GitHub Desktop, go to File > Clone Repository in the top menu. Select the URL tab, paste the repository's HTTPS link, choose your local folder path, and click Clone. 

#### 3. Open with Visual Studio

If you use Microsoft Visual Studio for your projects, you can clone repositories straight from the IDE:  
1. Open Visual Studio.
2. From the top menu bar, select Git > Clone Repository (or simply Clone depending on your version).
3. In the Repository location box, paste the repository's HTTPS URL, or choose the GitHub option to log in and select from your list of repositories.
4. Choose the local folder path where you want the files saved.
5. Click Clone.

#### 4. Download ZIP

If you just want a copy of the project files to work with immediately without setting up Git tools or command-line controls, you can download it as a compressed folder:
1. Navigate to the repository's main page on GitHub.com.
2. Click the green Code button near the top right of the file list.
3. Click Download ZIP at the bottom of the drop-down menu.
4. Once downloaded, locate the .zip file on your computer, right-click it to Extract All (or unzip it), and move the extracted folder to wherever you want to keep your project.

### 2. Running the project

For this you will need two terminal windows - one for the backend and one for the frontend.

1. In the first terminal write:
```bash
cd beveikZinojau.lt && dotnet run
```

2. In the second:
```bash
cd ClientApp && npm run dev
```
3. Click on the newly opened port

4. Enjoy)

## 5. Web Pages

1. **Sign in / Sign up**
2. **Main Page**
    - Choose a category;
    - Create a room;
    - Start a new game;
    - See user statistics;
    - View leaderboards.
3. **Category Selection**
4. **Game Room**
    - Game code;
    - Connected players;
    - Ready button
5. **Game Window**
    - Question/problem
    - Possible answers
    - Timer
    - Current results
    - Round number
    - Other players' scores
6. **Final results**

## 6. Project Architecture

### 6.1. Backend

1. User management
2. Game creation
3. Joining a game
4. Selection of questions
5. Checking answers
6. Score calculation
7. Saving results
8. Leaderboard generation

### 6.2. Frontend

1. Page rendering
2. User interface
3. Game state rendering

### 6.3. Database

1. **Games**
    - Id
    - UserId
    - GameMode
    - CreatedAt
    - EndedAt
    - Category
    - Status
    - FinalScore

2. **QuestionTexts**
    - Id
    - QuestionText
    - CorrectAnswer
    - CreatedAt
    - Category
    - Difficulty
    - GameId

3. **Categories**
    - Id
    - CategoryName

4. **GameResults**
    - Id
    - UserId
    - CategoryId
    - Difficulty
    - Score
    - QuestionsAnswered
    - CorrectAnswers
    - TotalAnswerTimeSeconds
    - PlayedAt
    - BestStreak
    - IsMultiplayer
      
5. **UserStats**
   - Id
   - UserId
   - CategoryId
   - TotalScore
   - GamesPlayed
   - GamesWon
   - GamesLost
   - TotalQuestions
   - CorrectAnswers
   - TotalAnswerTimeSeconds
   - RowVersion
   - BestStreak
     
6. **Countries**
   - Iso2
   - Name
   - Capital
   - Continent
   - Region
   - Neighbours
   - Flag
   - Outline
   - Map
  
7. **AccentuationEntries**
   - Id
   - Level
   - Word
   - Explanations
   - Rule
   - AccentedWord
   - Position
   - AccentType
  
8. **HistoryEvents**
   - Id
   - Scope
   - Period
   - Title
   - DisplayDate
   - Year
   - ExactDate

## 7. Tests

We use a variety of Unit and Integration tests for testing Categories, Game Rooms and Authentication, though Unit Tests are the majority. Currently, we sit at 90% line coverage.

## 8. Metrics

To Be Written

## 9. Technology Stack
- **Backend**: C# ASP.NET Core (.NET 10.0), SignalR
- **Frontend**: React.ts
- **Database**: PostgreSQL, Supabase
- **Metrics**: OpenTelemetry
- **Testing**: SQLite, Moq, Cobertura

## 10. Coding Style

