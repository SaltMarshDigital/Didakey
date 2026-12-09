# Learn Koine Greek

Koine (koy-nay) was the dominant language of the first century in the mediterranian, and is the language of the New Testament. Practice-Koine is built to help
students become better translators by practicing parsing verses and identifying parts of speech.

## Tech Stack

- **Frontend**: React with Vite, React Router, Redux Toolkit
- **Backend**: .NET 10 Web API with JWT authentication
- **Hosting**: Netlify (frontend)

## Getting Started

### Prerequisites

- Node.js 24 (see `.nvmrc`) and npm
- .NET 10 SDK

### Running the Application

#### 1. Install Frontend Dependencies

```bash
npm install
```

#### 2. Start the Backend API

Open a terminal and run:

```bash
cd backend/LearnGreekAPI
export PATH="$HOME/.dotnet:$PATH"
dotnet run
```

The backend will run on `http://localhost:5092`

#### 3. Start the Frontend

In a separate terminal:

```bash
npm run dev
```

The frontend will run on `http://localhost:5173`

### Authentication

The application now includes user authentication:
- The home page ("/") is public and accessible to everyone
- All other routes (vocabulary, parsing, verbs, about) require login
- Users can register or login from the login page
- User and score data are stored in PostgreSQL
- Authentication is off by default; set `VITE_AUTH_ENABLED=true` to turn it on (see `.env.example`)

### API Endpoints

- `POST /api/auth/register` - Register a new user
- `POST /api/auth/login` - Login with username and password

## Checks

Run these before opening a pull request; CI runs the same ones.

```bash
npm run lint      # ESLint
npm test          # Vitest (frontend unit tests)
npm run build     # production build
dotnet test learn-koine.sln   # backend tests
```

## Project Structure

```
learn-koine/
├── backend/
│   └── LearnGreekAPI/     # .NET Web API backend
│       ├── Controllers/    # API controllers
│       ├── Models/        # Data models
│       ├── Services/      # Business logic
│       └── Program.cs     # App configuration
├── src/
│   ├── AuthContext.jsx    # Authentication context
│   ├── Login.jsx          # Login/Register page
│   ├── ProtectedRoute.jsx # Route protection wrapper
│   └── ...                # Other React components
└── ...
```

## Attribution for base Greek Text:
Witness SR
Produced by the Center for New Testament Restoration (CNTR) 11/30/22
Copyright © 2022 by Alan Bunning released under Creative Commons Attribution 4.0 International License (CC BY-SA 4.0)`;

## Attribution for lexicon:
Taken from this GitHub repository
https://github.com/eliranwong/OpenGNT/tree/master/Lexicons
