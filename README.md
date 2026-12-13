# Educational Trivia Game Web Platform 

## 1. Project Description

This project aims to create an educational game platform where players can choose different categories and compete against each other by answering trivia questions or solving problems within a time limit. It is not enough to choose a correct answer, but to arrive at the solution faster than your opponents. Players will compete for the top places on the leaderboard or participate in real-time duels with each other. Our goal is to create a platform that integrates education, game elements, and competition under a single app.

## 2. User Flow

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

The player gets a countour of the country and must guess which country is represented by it with 4 possible answer variants.

5. Neighbouring countries

The user is presented with a country and is asked to choose which other country has a border with it. Like with other types, it has 4 possible answers.

Additional features: The player/host can freely choose the amount of questions.

### 3.2. History

This game mode focuses on aligning history events according to the chronological timeline. It has 2 scopes - Lithuania and the World, as well as the option to choose the historical period: Antiquity, Middle Ages, Early Modernity and Antiquity. The user can also choose the difficulty mode - Easy (4 events), Medium (6 events) and Hard (8 events).

### 3.3. Accentuation

This game mode helps players practice Lithuanian word stress. Each question shows a word without its stress mark. The player selects a letter and chooses a left, right, or circumflex stress mark; feedback shows the correct form and the word's accentuation rule. Players can choose one or more of five levels and set the number of questions. Each question has a 30-second time limit, with partial credit for selecting the correct letter but the wrong mark.

### 3.4. Mathematics

This game mode presents timed arithmetic questions for addition, subtraction, multiplication, and division. Players choose which operations to include and type each answer as an integer. Division questions are generated to have whole-number results. Time limits depend on the operation: 15 seconds for addition and subtraction, 20 seconds for multiplication, and 25 seconds for division. Players can also set the number of questions.

## 4. Web Pages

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

## 5. Project Architecture

### 5.1. Backend

1. User management
2. Game creation
3. Joining a game
4. Selection of questions
5. Checking answers
6. Score calculation
7. Saving results
8. Leaderboard generation

### 5.2. Frontend

1. Page rendering
2. User interface
3. Game state rendering

### 5.3. Database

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

## 6. Technology Stack
List the technologies and tools used:
- **Backend**: C# ASP.NET Core (.NET 10.0)
- **Frontend**: React.ts
- **Database**: PostgreSQL, Supabase

