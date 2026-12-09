Proje Brief'i — .NET için Açık Kaynak LLM Observability Platformu

Bu dosya projenin tek doğruluk kaynağıdır. Claude Code: her oturumda önce bu dosyayı ve CLAUDE.md'yi oku. Çalışma adı: llm-observability (kalıcı isim sonra belirlenecek; isim geçen yerleri tek bir sabitte/konfigte tut ki kolay değişsin).

0. Benimle nasıl çalışacaksın (en önemli bölüm)
Dil: Benimle Türkçe konuş. Kod, kod yorumları, commit mesajları, README, dokümanlar, issue ve PR metinleri İngilizce olsun (açık kaynak, global kitle).
Ben öğrenmek istiyorum. Bu proje CV'mde duracak ve mülakatlarda her detayını anlatacağım. Bu yüzden:
Her yeni özellikte önce plan yap, ben onaylamadan kod yazma.
Önemli her teknik kararda kısaca neden böyle yaptığını açıkla ve alternatifi söyle.
Mimari kararları docs/decisions/NNNN-title.md formatında kısa ADR olarak yaz (Context / Decision / Consequences).
Ben sormadan karmaşık "akıllı" çözümler ekleme. Basit, okunabilir, test edilebilir kod tercih et.
Küçük adımlar: Bir oturumda tek bir görev (tek bir GitHub issue). Bitince: build + test çalıştır, değişikliği özetle, commit mesajı öner. Kapsam dışı bir şey fark edersen yapma, "sonra yapılacaklar" olarak not et.
Kapsamı şişirme: Aşağıdaki "MVP dışında" listesindeki hiçbir şeyi ben istemeden ekleme.
Commit kuralları: Conventional Commits (feat(server): ..., fix(sdk): ..., docs: ..., chore: ..., test: ...). Commit mesajlarına Co-Authored-By satırı ekleme, "Claude", "AI generated" vb. hiçbir ifade yazma. PR açıklamalarına "Generated with Claude Code" satırı ekleme.
Emin olmadığın bir kütüphane API'si / paket sürümü varsa uydurma; resmi dokümantasyona bak ya da bana söyle.
Gizli bilgi: API key, connection string vb. asla koda yazılmaz; .env / user-secrets kullan, .env.example tut. .env dosyası .gitignore'da olmalı.
1. Vizyon

Tek cümle: .NET geliştiricilerinin LLM kullanan uygulamalarındaki her model çağrısını tek satır kodla kaydedip; prompt, cevap, token, maliyet, süre ve hataları güzel bir dashboard'da izleyebildiği, self-hosted, açık kaynak (MIT) bir observability platformu.

Problem: LLM uygulamaları "kara kutu". Hangi prompt ne cevap üretti, ne kadar tuttu, neden yavaş, nerede halüsinasyon var bilinmiyor. Bu alanda Langfuse, Helicone gibi araçlar var ama Python/JS odaklı. .NET ekosisteminde (Microsoft.Extensions.AI, Semantic Kernel) birinci sınıf, kolay kurulan, self-hosted bir araç neredeyse yok. Farkımız bu.

Hedef kullanıcı: ASP.NET Core / .NET ile LLM tabanlı özellik geliştiren ekipler ve bireysel geliştiriciler.

Başarı tanımı (v0.1):

Bir geliştirici docker compose up ile platformu 5 dakikada ayağa kaldırır.
NuGet paketini kurup tek satırla (.UseLlmObservability(...) benzeri) IChatClient'ına bağlar.
Uygulamasındaki LLM çağrıları dashboard'da anında görünür: liste, detay, token, maliyet, süre, hata.
2. Bileşenler ve teknoloji yığını
Bileşen	Klasör	Teknoloji	Görevi
.NET SDK	sdk/dotnet	.NET (güncel LTS), Microsoft.Extensions.AI	Uygulamadaki LLM çağrılarını yakalar, arka planda toplu olarak sunucuya gönderir. NuGet paketi olarak yayınlanır.
Server	server	ASP.NET Core (güncel LTS), EF Core, PostgreSQL	Ingestion API (veri alma) + Query API (dashboard'un okuduğu uçlar).
Web Dashboard	web	Next.js (App Router), TypeScript, Tailwind CSS, shadcn/ui, TanStack Query, Recharts	Trace listesi, detay, maliyet/token grafikleri.
Evaluator (Faz 4)	evaluator	Python 3.12+, FastAPI veya basit worker	LLM-as-judge kalite puanlama, hata gruplama. MVP'de yok, klasörü sadece README ile oluştur.
Deploy	deploy	Docker, docker-compose	Tek komutla tüm sistem.
Örnekler	samples	.NET console app	SDK kullanım örneği; gerçek LLM çağrısı yapar ve trace gönderir.
Dokümanlar	docs	Markdown	Mimari, ADR'ler, kurulum rehberi.

Sürüm seçimi: her bileşen için o anki güncel kararlı/LTS sürümü kullan, seçtiğin sürümü bana söyle ve global.json / package.json ile sabitle.

3. Mimari
[Kullanıcının .NET uygulaması]
   └─ IChatClient
        └─ ObservabilityChatClient (SDK, DelegatingChatClient)
              ├─ çağrıyı ölçer (süre, token, model, hata)
              └─ bellekteki kuyruğa atar → arka planda batch halinde
                     │  HTTP POST /api/v1/ingest  (Header: x-api-key)
                     ▼
[Server: ASP.NET Core]
   ├─ Ingestion endpoint → doğrular → Channel<T> kuyruğu → 202 Accepted (hemen döner)
   ├─ BackgroundService → kuyruktan okur → maliyeti hesaplar → EF Core ile PostgreSQL'e batch insert
   └─ Query API (/api/v1/traces, /api/v1/metrics ...) → dashboard için
                     │
                     ▼
[Web: Next.js] → Query API'yi çağırır → listeler, detaylar, grafikler

Temel tasarım ilkeleri:

SDK uygulamayı asla yavaşlatmaz ve asla çökertmez. Gönderim arka planda; sunucu kapalıysa sınırlı sayıda retry, kuyruk dolarsa en eski veriyi düşür ve logla. SDK hataları kullanıcının çağrısına exception olarak yansımaz.
Ingestion hızlı döner: endpoint veriyi doğrulayıp kuyruğa atar ve 202 Accepted döner; DB yazımı arka planda.
Idempotency: Trace ve Observation ID'leri SDK tarafında üretilir (GUID/ULID). Aynı ID tekrar gelirse upsert/ignore — retry'lar duplicate üretmez.
OpenTelemetry uyumuna açık: Alan isimlerinde OpenTelemetry GenAI semantic convention'larını (gen_ai.*) referans al, ileride OTLP ingestion eklenebilsin. (MVP'de OTLP yok.)
Tek kiracı, çok proje: Bir kurulumda birden çok Project olabilir; her projenin kendi API key'i var.
4. Veri modeli (başlangıç önerisi — plan aşamasında birlikte netleştireceğiz)

Project

Id, Name, CreatedAt

ApiKey

Id, ProjectId, Name, KeyPrefix (ör. ilk 8 karakter, UI'da göstermek için), KeyHash (key'in kendisi asla düz saklanmaz), CreatedAt, LastUsedAt, RevokedAt?

Trace — bir kullanıcı isteği / iş akışının tamamı

Id (SDK üretir), ProjectId, Name (ör. "chat-completion", "summarize-ticket"), StartTime, EndTime, DurationMs
UserId?, SessionId?, Tags (string dizisi), Metadata (JSONB)
Toplamlar (sorgu hızı için denormalize): TotalInputTokens, TotalOutputTokens, TotalCost, HasError

Observation — trace içindeki her adım (MVP'de ağırlıkla LLM çağrıları)

Id, TraceId, ParentObservationId? (iç içe adımlar için ağaç yapısı), Type (Generation | Span | Event)
Name, StartTime, EndTime, DurationMs
Provider (openai, azure-openai, ollama...), Model
Input (JSONB — mesaj listesi), Output (JSONB), ModelParameters (JSONB — temperature, max_tokens...)
InputTokens, OutputTokens, TotalTokens, Cost (decimal), CostCurrency (USD)
Status (Success | Error), ErrorMessage?, Metadata (JSONB)

ModelPrice — maliyet hesaplama tablosu

Id, ModelPattern (ör. gpt-4o*), InputPricePer1M, OutputPricePer1M, Currency, ValidFrom
Başlangıç verisi seed ile gelir; kullanıcı ekleyip düzenleyebilir (UI'ı Faz 2'de).

İndeksler: Trace(ProjectId, StartTime DESC), Observation(TraceId), Observation(ProjectId, Model, StartTime). Liste sorguları cursor-based pagination ile.

5. Ingestion API sözleşmesi (taslak)

POST /api/v1/ingest — Header: x-api-key: <key> — Body:

json
{
  "sdk": { "name": "dotnet", "version": "0.1.0" },
  "batch": [
    {
      "type": "trace",
      "id": "01J...",
      "name": "support-reply",
      "startTime": "2026-12-09T09:00:00.000Z",
      "endTime": "2026-12-09T09:00:01.250Z",
      "userId": "u-42",
      "sessionId": "s-7",
      "tags": ["prod"],
      "metadata": {}
    },
    {
      "type": "observation",
      "id": "01J...",
      "traceId": "01J...",
      "parentObservationId": null,
      "observationType": "generation",
      "name": "chat",
      "startTime": "...",
      "endTime": "...",
      "provider": "openai",
      "model": "gpt-4o-mini",
      "input": [{ "role": "user", "content": "..." }],
      "output": { "role": "assistant", "content": "..." },
      "modelParameters": { "temperature": 0.2 },
      "usage": { "inputTokens": 120, "outputTokens": 340 },
      "status": "success",
      "errorMessage": null,
      "metadata": {}
    }
  ]
}
Yanıt: 202 Accepted + { "accepted": n, "rejected": [{ "id": "...", "reason": "..." }] }
Batch limiti (ör. 500 öğe / 5 MB), aşılırsa 413.
Geçersiz key → 401. Doğrulama hatası olan öğeler reddedilir, diğerleri kabul edilir (kısmi başarı).
Maliyet SDK'dan gelmez; server ModelPrice tablosundan hesaplar (gelirse override olarak kullanılabilir).
Sözleşmeyi OpenAPI ile dokümante et (Swagger/Scalar).

Query API (dashboard için, taslak):

GET /api/v1/traces?from&to&model&status&search&cursor&limit
GET /api/v1/traces/{id} (observation ağacı dahil)
GET /api/v1/metrics/overview?from&to (toplam çağrı, token, maliyet, hata oranı, ortalama/p95 süre)
GET /api/v1/metrics/timeseries?from&to&interval=day&groupBy=model
GET /api/v1/models (filtre dropdown'u için)
6. .NET SDK tasarımı

Hedef kullanım (örnek, nihai API'yi birlikte netleştireceğiz):

csharp
builder.Services.AddLlmObservability(o =>
{
    o.Endpoint = new Uri("http://localhost:5080");
    o.ApiKey = builder.Configuration["LlmObs:ApiKey"];
});

builder.Services.AddChatClient(sp => new OpenAIClient(key).GetChatClient("gpt-4o-mini").AsIChatClient())
    .UseLlmObservability();   // tek satır entegrasyon

Gereksinimler:

Microsoft.Extensions.AI IChatClient üzerine DelegatingChatClient olarak çalışır. Hem GetResponseAsync hem streaming (GetStreamingResponseAsync) desteklenir; streaming'de token/usage bilgisi stream bitince toplanır.
Trace bağlamı: using var trace = observer.StartTrace("support-reply", userId: ...) ile manuel trace açılabilir; açılmamışsa her çağrı kendi otomatik trace'ini oluşturur. Bağlam AsyncLocal / Activity ile taşınır.
Arka plan gönderici: Channel<T> + BackgroundService (veya IHostedService); batch boyutu ve flush aralığı ayarlanabilir (ör. 100 öğe / 2 sn); uygulama kapanırken kalanları flush eder.
Hata dayanıklılığı: üstel geri çekilmeli sınırlı retry, sınırlı kuyruk kapasitesi, hiçbir koşulda kullanıcı çağrısını bozmaz. Kendi iç hatalarını ILogger ile loglar.
Gizlilik ayarı: CaptureContent = true/false — false ise prompt/cevap içeriği gönderilmez, sadece metrikler gider.
Bağımlılık minimum: yalnızca Microsoft.Extensions.AI.Abstractions, Microsoft.Extensions.Hosting.Abstractions, Microsoft.Extensions.Http vb.
Paket: LlmObservability.Sdk (geçici isim), SourceLink, XML doc, README'li NuGet paketi.
7. Web Dashboard

Sayfalar (MVP):

Overview — seçilen tarih aralığında: toplam çağrı, toplam token, toplam maliyet, hata oranı, p95 süre kartları; günlük maliyet ve token grafikleri (model bazında kırılım); en pahalı 10 trace.
Traces — tablo: zaman, isim, model(ler), süre, token, maliyet, durum. Filtreler: tarih aralığı, model, durum, metin arama. Cursor pagination. Satıra tıklayınca detay.
Trace detayı — üstte özet; solda observation ağacı (zaman çizelgesi/waterfall görünümü güzel olur); sağda seçili observation'ın input mesajları, output, model parametreleri, token, maliyet, hata. Uzun içerikler katlanabilir, JSON güzel biçimlenir, kopyala butonu.
Settings — proje bilgisi, API key oluşturma/iptal etme (key yalnızca oluşturulduğu an bir kez gösterilir).

UI ilkeleri: Temiz, modern, koyu/açık tema, responsive. Loading ve boş durumlar (empty state) düzgün tasarlanmış olsun — boş dashboard'da "SDK'yı nasıl bağlarım" rehberi göster. README'deki demo GIF bu ekranlardan çekilecek, o yüzden görsel kalite önemli.

Dashboard kimlik doğrulaması: MVP'de basit tut — tek admin kullanıcısı (env'den gelen kullanıcı adı/şifre) veya self-hosted varsayımıyla hafif bir oturum. Seçenekleri planda bana sun; çok kullanıcılı/rol yönetimi MVP dışında.

8. Kalite, test, CI
Server: xUnit; entegrasyon testleri için WebApplicationFactory + Testcontainers (PostgreSQL). Ingestion, auth, maliyet hesabı, query filtreleri test edilir.
SDK: xUnit; sahte (fake) IChatClient ve sahte HTTP handler ile: doğru payload gidiyor mu, batching, retry, sunucu kapalıyken kullanıcı çağrısı bozulmuyor mu, streaming.
Web: TypeScript strict; ESLint + Prettier; kritik bileşenler için Vitest; (sonra) Playwright ile bir uçtan uca senaryo.
Kod stili: .NET tarafında .editorconfig, nullable enabled, warnings as errors (makul ölçüde). Katmanlar basit: gereksiz soyutlama, repository-over-EF gibi fazlalıklar yok.
CI (GitHub Actions): her PR'da: dotnet build + test, web lint + typecheck + build. Tag atılınca NuGet publish (Faz 1 sonunda).
Docker: deploy/docker-compose.yml → postgres + server + web. Migrations server açılışında otomatik uygulanır (dev/self-host için). docker compose up sonrası dashboard http://localhost:3000'de açılır.
9. Repo yapısı
/
├─ sdk/dotnet/            # LlmObservability.Sdk + testleri
├─ server/                # ASP.NET Core API + testleri
├─ web/                   # Next.js dashboard
├─ evaluator/             # (Faz 4) Python — şimdilik sadece README
├─ samples/               # SDK kullanan örnek console app
├─ deploy/                # docker-compose, Dockerfile'lar, .env.example
├─ docs/
│  ├─ decisions/          # ADR'ler
│  └─ architecture.md
├─ .github/workflows/     # CI
├─ CLAUDE.md              # Claude Code için kısa kurallar ve komutlar
├─ PROJECT_BRIEF.md       # bu dosya
├─ README.md
├─ CONTRIBUTING.md
└─ LICENSE (MIT)
10. Yol haritası

Faz 1 — MVP (hedef ~5 hafta)

H0: Tasarım netleştirme, monorepo iskeleti, CLAUDE.md, docker-compose (postgres), ilk ADR'ler.
H1: Server — veri modeli + migrations, API key auth, POST /api/v1/ingest, Channel + BackgroundService, entegrasyon testleri.
H2: SDK — DelegatingChatClient, trace bağlamı, batching gönderici, streaming, testler; samples/ ile uçtan uca çalışan demo.
H3: Web — Traces listesi + Trace detayı + Query API uçları.
H4: Maliyet hesabı (ModelPrice + seed), Overview sayfası ve grafikler, filtreler.
H5: Docker ile tek komut kurulum, CI, README (demo GIF, mimari diyagram, quickstart), NuGet yayını, v0.1.0 release.

Faz 2 — Prompt yönetimi ve versiyonlama, playground, model fiyat ayarları UI'ı. Faz 3 — Semantic Kernel entegrasyonu, OTLP ingestion, kullanıcı/oturum görünümleri. Faz 4 — Python evaluator: LLM-as-judge skorlama, dataset'ler, embedding ile benzer hata gruplama.

MVP DIŞINDA (ben istemeden ekleme): çok kullanıcılı yetkilendirme/roller, multi-tenancy/SaaS, ClickHouse, Kubernetes/Helm, prompt yönetimi, evaluator, alerting, OTLP, diğer dillerde SDK.

11. MVP kabul kriterleri (Definition of Done)
[ ] Temiz bir makinede docker compose up → dashboard açılıyor, ilk proje ve API key oluşturulabiliyor.
[ ] samples/ uygulaması çalıştırılınca trace'ler 5 saniye içinde dashboard'da görünüyor.
[ ] Streaming ve normal çağrılar doğru token ve maliyetle kaydediliyor; hatalı çağrılar Error olarak görünüyor.
[ ] Server kapalıyken örnek uygulama çalışmaya devam ediyor (SDK çökertmiyor).
[ ] Tüm testler ve CI yeşil.
[ ] README: proje ne yapar, ekran görüntüsü/GIF, 5 dakikalık quickstart, mimari diyagram, katkı rehberi linki.
[ ] NuGet'te 0.1.0 paketi, GitHub'da v0.1.0 release.
12. İlk oturumda yapılacak
Bu brief'i oku; belirsiz ya da itiraz ettiğin noktaları soru listesi olarak bana sor (özellikle: sürüm seçimleri, dashboard auth yaklaşımı, ID formatı, SDK public API'si).
Netleşince plan modunda Hafta 0'ın planını çıkar: klasör iskeleti, solution/proje dosyaları, .editorconfig, .gitignore, deploy/docker-compose.yml (sadece postgres), CLAUDE.md taslağı (build/test/run komutları + bu dosyadaki kurallar özeti), ilk ADR'ler (monorepo, PostgreSQL, Channel tabanlı ingestion).
Ben onaylayınca uygula, build'in geçtiğini göster, commit mesajı öner.
Faz 1'in görevlerini GitHub issue'larına dönüştürülebilecek bir liste halinde çıkar (başlık + kısa açıklama + kabul kriteri).
