# AI-Driven ERP with Intelligent Avatar and Voice Interaction

> Final Year Project prototype developed to make Enterprise Resource Planning (ERP) systems easier to learn and use through natural-language interaction, retrieval-augmented guidance, voice input/output, and a 3D avatar interface.

**Student:** Lim Chew Ker (CK)  
**Programme:** Bachelor of Computer Science (Hons.) Artificial Intelligence  
**Institution:** Multimedia University (MMU)  
**Repository:** `LimChewKer/FYP`

---

## 1. Project Overview

ERP systems contain many modules, menus, forms, and operational procedures. New or occasional users may need substantial time to learn the correct navigation path, understand ERP terminology, and locate the required information.

This project provides a conversational assistant that allows a user to communicate with an ERP-related system using normal text or speech. The application translates multilingual input into English, identifies the user's intent and important entities, retrieves relevant ERP instructions or structured records, and presents the result through a chat interface, an ERP context panel, and a speaking 3D avatar.

The system is implemented as an **ASP.NET Core Blazor application on .NET 8**. It combines:

- Natural Language Understanding (NLU)
- Retrieval-Augmented Generation (RAG)
- Scheme-based structured ERP queries
- Multilingual translation
- Speech-to-text and text-to-speech
- A 3D avatar with speech/lip-synchronization support
- A local dummy ERP database for safe demonstration

This repository is an academic prototype. It is not intended to replace a production ERP system or execute uncontrolled business transactions.

---

## 2. Project Objectives

The project has three main objectives:

1. **Develop an NLU component** that identifies the user's ERP-related intent and extracts useful entities from natural-language requests.
2. **Develop a RAG-based assistance component** that retrieves relevant ERP procedures and user-guide information instead of relying only on generic AI knowledge.
3. **Develop an interactive avatar and voice interface** that enables users to communicate with the ERP assistant using speech and receive spoken, visually presented responses.

---

## 3. Main Features

### 3.1 Multilingual Text and Voice Input

Users can enter a request by typing or by using speech recognition. The interface provides language options such as:

- English
- Mandarin Chinese
- Bahasa Melayu
- Japanese
- Thai

Non-English input is translated into English before NLU and retrieval processing. This provides a common processing language while allowing users to interact in their preferred language.

### 3.2 Natural Language Understanding

The NLU pipeline performs two main tasks:

- **Intent classification:** predicts the ERP operation or information category requested by the user.
- **Entity extraction:** identifies useful values such as dates, quantities, product identifiers, order references, invoice references, and other supported ERP fields.

The intent model is stored in:

```text
MLModels/nlu_intent_model.zip
```

The main NLU implementation is located in:

```text
Services/NLU/
```

### 3.3 Retrieval-Augmented ERP Guidance

The RAG component retrieves information from ERP user guides stored in the repository. It is used for questions such as:

- How do I create a sales order?
- How do I perform a cycle count?
- How do I create a Goods Receipt Note?
- How do I issue materials to production?
- How do I generate an invoice or packing list?

The source documents cover areas including:

- Inventory
- Procurement
- Production
- Sales

The runtime guidance files are stored in:

```text
RagData/
```

The included PDF files are reference/source documents. The lightweight runtime retrieval component primarily uses the structured text versions of the guides.

### 3.4 Structured ERP Data Queries

For requests that require structured ERP records, the system can route the request to scheme-based query services. These services provide controlled access to supported ERP domains such as:

- Employees
- Inventory
- Invoices
- Orders

The relevant services are located in:

```text
Services/Schemes/
Services/SmartErpQueryInterpreterService.cs
Services/DummyErpApiClient.cs
Services/DummyErpDatabaseService.cs
```

The demonstration database is stored at:

```text
App_Data/dummy-erp.db
```

The database contains dummy data only and does not represent real organizational records.

### 3.5 AI-Assisted Response Generation

The application can use the Groq API to convert retrieved information and structured results into a clearer conversational response. The AI component is grounded with ERP context where available to reduce unsupported or irrelevant answers.

API credentials must be stored locally and must never be committed to GitHub.

### 3.6 ERP Context Panel

Besides displaying a conversational answer, the interface can show structured results in an ERP context table. This helps the user inspect information such as:

- Predicted intent
- Confidence score
- Extracted entities
- Retrieved ERP fields
- Structured database results

### 3.7 3D Avatar, Text-to-Speech, and Lip Synchronization

The application displays a GLB-based 3D avatar in the assistant interface. Browser speech synthesis is used to speak the AI response, while the avatar component provides a more interactive presentation of the response.

Related files are stored in:

```text
wwwroot/js/
wwwroot/models/
wwwroot/models/textures/
```

---

## 4. System Architecture

```mermaid
flowchart LR
    U[User] --> UI[Blazor Conversational Interface]

    UI -->|Typed input| T[Input Processing]
    UI -->|Voice input| STT[Browser Speech-to-Text]
    STT --> T

    T --> TR[Multilingual Translation]
    TR --> UA[Unified Assistant Service]

    UA --> NLU[NLU Pipeline]
    NLU --> IC[Intent Classification]
    NLU --> EE[Entity Extraction]

    UA --> RT{Request Routing}

    RT -->|ERP procedure or guidance| RAG[RAG Service]
    RAG --> DOCS[(ERP User Guides)]

    RT -->|Structured ERP information| SQ[Scheme-Based Query Interpreter]
    SQ --> DB[(Dummy ERP Database)]

    RAG --> RESP[Response Construction]
    DB --> RESP
    IC --> RESP
    EE --> RESP

    RESP --> LLM[Groq-Assisted Natural-Language Response]
    LLM --> OUT[Chat and ERP Context Output]
    OUT --> TTS[Text-to-Speech]
    TTS --> AV[3D Avatar and Lip Synchronization]
```

### Processing Flow

1. The user types a message or records speech.
2. Speech input is converted into text by the browser speech-recognition API.
3. The message is translated into English when required.
4. The NLU component predicts the intent and extracts supported entities.
5. The unified assistant determines whether the request requires ERP guidance, structured ERP data, or a fallback response.
6. The RAG service retrieves relevant procedures from the ERP guides, while scheme-based services handle supported structured queries.
7. Retrieved evidence is converted into a user-friendly answer.
8. The result is shown in the chat and ERP context panel.
9. The response can be spoken through the avatar interface.

---

## 5. Technology Stack

| Area | Technology |
|---|---|
| Application framework | ASP.NET Core Blazor Interactive Server |
| Runtime | .NET 8 |
| Programming language | C# |
| Front end | Razor Components, HTML, CSS, JavaScript |
| Machine learning | ML.NET |
| Intent model | Pre-trained ML.NET model (`.zip`) |
| Entity extraction | Rule-based extraction and regular expressions |
| Retrieval | Local ERP guide parsing and relevance matching |
| AI response service | Groq API |
| Translation | External translation endpoint |
| Voice input | Web Speech Recognition API |
| Voice output | Web Speech Synthesis API |
| Avatar | GLB 3D models and browser-based JavaScript rendering |
| Demonstration data | Local dummy ERP database |

---

## 6. Repository Structure

```text
FYP/
├── App_Data/
│   └── dummy-erp.db                 # Local demonstration ERP database
├── Components/
│   ├── Layout/                      # Application layout and navigation
│   ├── Pages/
│   │   └── AiAssistant.razor        # Main conversational assistant page
│   ├── App.razor
│   └── Routes.razor
├── MLModels/
│   └── nlu_intent_model.zip         # Trained intent-classification model
├── Models/                          # Shared request, response, and table models
├── Rag/
│   ├── Ingestion/                   # ERP guide text parsing
│   ├── Models/                      # RAG section and message models
│   └── Runtime/                     # RAG store and retrieval services
├── RagData/
│   ├── Pdf/                         # Original/reference ERP guide PDFs
│   └── *.txt                        # Runtime ERP knowledge documents
├── Services/
│   ├── NLU/                         # Intent classifier and entity extractor
│   ├── Schemes/                     # Controlled ERP query schemes
│   ├── DummyErpApiClient.cs
│   ├── DummyErpDatabaseService.cs
│   ├── FreeTranslateProxy.cs
│   ├── GroqRagResponseService.cs
│   ├── SmartErpQueryInterpreterService.cs
│   └── UnifiedAssistantService.cs
├── wwwroot/
│   ├── images/                      # Interface images
│   ├── js/                          # Speech and avatar scripts
│   ├── models/                      # GLB avatar models
│   └── models/textures/             # Avatar textures
├── appsettings.json                 # Public, non-secret configuration only
├── ErpTranslateNluRagApp.csproj
├── Program.cs                       # Dependency injection and application setup
└── README.md
```

Generated folders such as `bin/`, `obj/`, and `.vs/` should not be committed.

---

## 7. Prerequisites

Install the following before running the project:

- Windows 10/11, macOS, or Linux
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022, Visual Studio Code, or another .NET-compatible IDE
- Git
- A modern Chromium-based browser such as Google Chrome or Microsoft Edge
- Internet access for translation, Groq responses, and browser speech services
- A valid Groq API key when AI-generated responses are enabled

For the best speech-recognition compatibility, use the latest version of Chrome or Edge and permit microphone access when requested.

---

## 8. Installation and Setup

### 8.1 Clone the Repository

```bash
git clone https://github.com/LimChewKer/FYP.git
cd FYP
```

### 8.2 Restore Dependencies

```bash
dotnet restore
```

### 8.3 Configure the Groq API Key Securely

Do **not** place a real API key in `appsettings.json` or commit it to GitHub.

Use ASP.NET Core User Secrets during local development:

```bash
dotnet user-secrets init
dotnet user-secrets set "Groq:ApiKey" "YOUR_GROQ_API_KEY"
```

If User Secrets have already been initialized, only the second command is required.

A public configuration file may contain an empty placeholder:

```json
{
  "Groq": {
    "ApiKey": ""
  }
}
```

The following files should remain ignored by Git:

```gitignore
appsettings.Development.json
.env
.env.*
```

### 8.4 Restore Large Avatar Files

Some GLB avatar files are larger than GitHub's recommended standard Git file size. If Git LFS is configured for the repository, run:

```bash
git lfs install
git lfs pull
```

### 8.5 Run the Application

```bash
dotnet run
```

The terminal will show the local application URL, normally similar to:

```text
https://localhost:7xxx
http://localhost:5xxx
```

Open the displayed HTTPS URL in Chrome or Edge.

### 8.6 Run with Visual Studio

1. Open `ErpTranslateNluRagApp.csproj` or the solution file in Visual Studio.
2. Allow NuGet packages to restore.
3. Confirm that the Groq API key is stored through User Secrets.
4. Select the HTTPS profile.
5. Press **F5** or select **Start Debugging**.

---

## 9. How to Use the System

1. Open the AI assistant page from the application dashboard.
2. Select the speech-recognition language when using voice input.
3. Enter a question in the message box or press the microphone button and speak.
4. Submit the request.
5. Review the conversational response.
6. Check the ERP context panel for structured fields, predicted intent, entities, or retrieved data.
7. Use the speak function to hear the response through text-to-speech and the avatar interface.

### Example Questions

#### ERP Procedure Questions

```text
How do I create a sales order?
How can I perform a cycle count?
What are the steps to create a Goods Receipt Note?
How do I issue materials to production?
How can I print an invoice?
```

#### Structured ERP Questions

```text
Show the available inventory items.
Find the details of invoice 1001.
Show the status of order 1001.
Display the employee information for employee 1.
```

The exact result depends on the intents, schemes, and dummy records included in the current version of the project.

#### Multilingual Examples

```text
怎样建立销售订单？
Bagaimana saya membuat pesanan jualan?
在庫を確認する方法は？
```

---

## 10. Adding or Updating ERP Knowledge

### 10.1 Add a New ERP Guide Section

Add or edit a `.txt` file inside `RagData/` using the following structure:

```text
Section Title (Module > Menu > Page)

Purpose: Briefly explain the purpose of this ERP function.

1. First instruction.
2. Second instruction.
3. Third instruction.
```

Example:

```text
Sales Order (Sales > Transaction > Sales Order)

Purpose: Create an internal document that records a customer's requested products and quantities.

1. Click New.
2. Select the customer code.
3. Add the product code and order quantity.
4. Click Save.
```

After changing RAG data, rebuild and restart the application so that the runtime store reloads the documents.

### 10.2 Replace the NLU Model

Place the updated model at:

```text
MLModels/nlu_intent_model.zip
```

The replacement model must use input and output columns compatible with the application's `IntentInput` and `IntentPrediction` classes.

### 10.3 Update Dummy ERP Records

The demonstration database is located at:

```text
App_Data/dummy-erp.db
```

Back up the database before changing its schema or seeded records. Any schema modification must also be reflected in the database service and query-scheme classes.

### 10.4 Replace the Avatar

Place compatible `.glb` files in:

```text
wwwroot/models/
```

Then update the relevant JavaScript avatar loader to reference the selected model. Verify model orientation, scale, animation names, morph targets, texture paths, and browser performance.

---

## 11. Suggested Demonstration Flow

A panel or supervisor can evaluate the main functions using the following sequence:

1. **Text interaction:** enter an English ERP procedure question.
2. **RAG verification:** confirm that the answer is based on the relevant ERP guide and returns procedural steps.
3. **NLU verification:** display the detected intent, confidence score, and extracted entities.
4. **Structured query:** request an inventory, invoice, order, or employee record from the dummy ERP database.
5. **Multilingual interaction:** repeat a question in Chinese or Bahasa Melayu.
6. **Voice input:** use speech-to-text to enter the request.
7. **Avatar output:** play the AI response through text-to-speech and observe the avatar interaction.
8. **Fallback handling:** enter an unrelated or unsupported question and confirm that the system returns a controlled response instead of fabricating an ERP result.

---

## 12. Verification Checklist

| Test | Expected Result |
|---|---|
| Application startup | The Blazor application opens without an unhandled exception. |
| NLU model loading | The model is found in `MLModels/` and returns an intent. |
| Entity extraction | Supported dates, quantities, product codes, or references are displayed. |
| RAG question | A relevant ERP module, purpose, and procedure are returned. |
| Structured query | Matching dummy ERP data are shown in the context panel. |
| Multilingual input | The request is translated and processed successfully. |
| Speech-to-text | Spoken words appear in the input field. |
| Text-to-speech | The assistant response is spoken by the browser. |
| Avatar rendering | The GLB avatar loads without a missing-file or texture error. |
| Secret protection | No real API key appears in tracked files or Git history. |

---

## 13. Current Limitations

This prototype has the following limitations:

- It uses a local dummy ERP database rather than a live enterprise ERP platform.
- The supported intents, entities, and query schemes cover selected demonstration scenarios only.
- The retrieval component is optimized for a controlled set of ERP guides and is not designed for a very large document collection.
- Translation, Groq responses, and some browser speech functions require internet access.
- Speech-recognition quality depends on the browser, microphone, accent, background noise, and selected language.
- Browser support for speech recognition and synthesis is not fully consistent across all platforms.
- The prototype does not yet implement full production authentication, role-based authorization, audit logging, or transaction approval controls.
- AI-generated wording may still require user verification, especially for business-critical decisions.
- Large 3D models may increase clone time, page loading time, and graphics-memory usage.
- The system should be treated as an assistance interface, not as an autonomous decision-maker.

---

## 14. Future Improvements

Potential extensions include:

- Integration with a real ERP API under controlled permissions
- Role-based access control for employees, supervisors, and administrators
- Vector embeddings and semantic search for larger ERP document collections
- Citation display showing the exact guide and section used for each answer
- Additional intent classes and domain-specific entity extractors
- Better confidence-based fallback and clarification questions
- Improved multilingual response generation instead of English-only normalization
- More accurate avatar lip synchronization and facial expressions
- Conversation memory for multi-turn ERP tasks
- Audit logs for every assistant request and retrieved record
- Containerized deployment and automated tests
- Performance monitoring and user feedback analytics

---

## 15. Security and Responsible Use

- Never commit API keys, passwords, access tokens, private connection strings, or real company data.
- Use User Secrets, environment variables, or a managed secret store.
- Revoke and replace a credential immediately if it appears in a commit, screenshot, chat message, or public log.
- Do not use the dummy query layer as a direct template for unrestricted production database access.
- Validate user input and apply authorization before connecting the assistant to a real ERP system.
- Use read-only access for initial ERP integrations whenever possible.
- Require human confirmation for changes involving orders, inventory, payments, employees, or other business records.
- Verify AI-generated answers against the retrieved ERP source and organizational procedures.

Before pushing, check that no Groq key is present:

```bash
git grep -n "gsk_" HEAD
```

No output should be returned.

---

## 16. Common Troubleshooting

### NLU Model Not Found

Confirm that this file exists:

```text
MLModels/nlu_intent_model.zip
```

Then rebuild:

```bash
dotnet clean
dotnet restore
dotnet build
```

### Groq Request Fails

Check that:

- The API key is valid and has not been revoked.
- The key is stored under the configuration path expected by the service.
- Internet access is available.
- The selected Groq model is accessible to the account.
- The application log does not show an HTTP authentication or rate-limit error.

### Microphone Does Not Work

- Use Chrome or Edge.
- Open the HTTPS application URL.
- Allow microphone access in the browser.
- Check the operating-system microphone privacy settings.
- Confirm that the correct recognition language is selected.

### Avatar Does Not Load

- Confirm that the referenced `.glb` file exists in `wwwroot/models/`.
- Confirm that Git LFS files were downloaded.
- Check the browser developer console for model, texture, or JavaScript errors.
- Confirm that `.glb` files are served as `model/gltf-binary`.

### RAG Returns No Relevant Information

- Confirm that the relevant `.txt` guide exists in `RagData/`.
- Check that the section heading follows the expected format.
- Use important words from the ERP function title in the question.
- Restart the application after changing the guide files.

### GitHub Rejects a Push

If GitHub reports secret-scanning or repository-rule violations:

1. Remove the secret from the file.
2. Remove ignored files from Git tracking using `git rm --cached <file>`.
3. Rewrite or amend the affected commit.
4. Revoke the exposed credential.
5. Verify the commit before pushing again.

---

## 17. Build for Release

Create a release build with:

```bash
dotnet publish -c Release -o ./publish
```

Before deployment, configure production secrets outside the repository and test the published output in the target environment.

---

## 18. Academic Notice

This system was developed as a Final Year Project to demonstrate the feasibility of combining NLU, RAG, structured ERP querying, multilingual interaction, and an intelligent avatar interface.

The project is intended for academic evaluation, demonstration, and further research. All ERP data included in the repository should be dummy or non-sensitive data. The prototype should not be connected to a production ERP environment without additional security, authorization, validation, logging, and governance controls.

---

## 19. Author

**Lim Chew Ker (CK)**  
Bachelor of Computer Science (Hons.) Artificial Intelligence  
Multimedia University
