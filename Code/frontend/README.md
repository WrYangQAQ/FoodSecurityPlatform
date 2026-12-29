# 食安链 · 食品安全溯源平台前端

基于 Vue 3 + TypeScript + Vite 的单页应用，对接 `Code/backend`（.NET 10 / ASP.NET Core）已实现的 REST 接口。覆盖公开溯源、主体与产品档案、批次与环节采集、溯源码、检测报告、召回通知、哈希链校验、监管驾驶舱与系统管理。

---

## 一、技术栈

| 分类 | 选型 |
| :--- | :--- |
| 框架 | Vue 3（`<script setup>` + Composition API） |
| 语言 | TypeScript（核心接口均有显式类型） |
| 构建 | Vite 6 |
| 路由 | Vue Router 4（`meta.requiresAuth` / `meta.roles`） |
| 状态 | Pinia（auth / notification） |
| 请求 | Axios（统一解包、双令牌自动刷新、blob 下载） |
| UI | Element Plus（中文语言包） |
| 图表 | ECharts 5 |
| 二维码 | qrcode |

---

## 二、启动方式

### 1. 后端前提

前端依赖后端真实接口，请先启动后端：

```bash
cd Code/backend
# 1) 在 appsettings.json 配置 ConnectionStrings:FoodSecurityDB 与 Jwt:SigningKey（至少 32 字符）
# 2) 数据库不存在时执行迁移
dotnet ef database update
# 3) 启动，默认 http://localhost:5052
dotnet run
```

> 仓库中的 `appsettings.json` 已清空连接字符串与 JWT 签名密钥，**必须自行配置后才能启动后端**。
> 后端 `Security:AllowedOrigins` 默认已包含 `http://localhost:5173` 与 `http://127.0.0.1:5173`。

### 2. 前端启动

```bash
cd Code/frontend
npm install
npm run dev
```

浏览器访问终端输出的地址，默认 `http://127.0.0.1:5173`。

### 3. 构建与预览

```bash
npm run build      # vue-tsc --noEmit && vite build，产物在 dist/
npm run preview    # 本地预览生产构建
npm run type-check # 仅做 TypeScript 检查
```

### 4. 环境变量

`.env.development`：

```ini
VITE_API_BASE_URL=http://localhost:5052
```

- 所有构建模式未配置时，代码回退到 `http://localhost:5052`（见 `src/config.ts`）。
- 生产部署请新建 `.env.production` 并填写实际 API 地址；前端为纯静态 SPA，部署时需将未知路径回退到 `index.html`。
- 可选（仅本地演示）：在 `.env.local`（已被 `.gitignore` 忽略）中设置
  `VITE_DEMO_PASSWORD` / `VITE_ADMIN_PASSWORD`，登录页“演示账号”按钮会自动填入密码；未设置时只填入用户名。
  这两个变量会被打包进前端代码，**生产环境禁止设置**。

---

## 三、演示账号

后端启用种子数据（`Seed:Enabled=true`，Development 配置默认开启）后可使用：

| 账号 | 密码 | 角色 | 关联主体 |
| :--- | :--- | :--- | :--- |
| `admin` | 由本地 Seed 配置提供 | 管理员 | 无 |
| `regulator1` | 由本地 Seed 配置提供 | 监管人员 | 无 |
| `farmer1` | 由本地 Seed 配置提供 | 农户 | 绿源家庭农场 |
| `enterprise1` | 由本地 Seed 配置提供 | 生产企业 | 鲜达食品加工有限公司 |
| `inspector1` | 由本地 Seed 配置提供 | 检测机构 | 市食品质量检测中心 |
| `consumer1` | 由本地 Seed 配置提供 | 消费者 | 无 |

演示溯源码：`FT202611275B64ED8DF61BB7AA`（奶油生菜批次 `BN20261127B6B30B`）。

> 登录页需要图形验证码；连续输错密码会触发后端锁定策略。
> 主体注册账号默认待审核，需监管人员在“主体审核”通过后才能登录。

---

## 四、功能与角色

### 公开页面（无需登录）

- **首页**：平台介绍、溯源码输入、演示码复制、产品预览、角色入口。
- **溯源查询** `/trace?code=...`：
  - 校验结论（哈希链完整 / 异常 / 溯源码无效）、产品与批次信息、产地、生产日期、保质期、数量；
  - 垂直时间线动态渲染各环节 `payload` 业务字段（中文标签）；
  - 附件仅展示文件名、类型、摘要短码，**不提供下载**；
  - 检测报告摘要、召回警示、存证数量、链尾摘要短码；
  - “验证存证”抽屉逐条展示快照摘要、块摘要、链接、业务数据校验结果；
  - 无效码（后端 HTTP 404）有独立异常态，不会导致页面崩溃。
- **产品目录** `/products`、**产品详情** `/products/:id`：仅展示启用产品的公开档案。

### 消费者 `CONSUMER`

- 公开溯源查询、产品目录、个人中心、我的召回通知。
- 登录后默认进入个人中心，可从侧边栏进入公开服务页面。

### 农户 `FARMER` / 生产企业 `ENTERPRISE`

- **主体档案**：`GET/PUT /api/subjects/mine`，资质附件上传（字段 `files`）、删除、下载；页面展示并支持复制主体数字编号，便于提供给批次授权方。
- **产品档案**：新增、编辑、上下架（企业/农户仅能看到自己主体的产品）。
- **我的批次**：登记批次、筛选、查看批次全 tabs。
- **批次参与方**：独立页面按批次管理参与主体授权，支持检索主体（监管/管理员）、追加授权与撤销；也可在批次详情“参与主体”Tab 内完成同样操作。
- **环节采集**：依据当前主体在批次中的授权角色展示可选环节类型；支持草稿、编辑、附件（字段 `file`）、提交存证；已存证记录只读并展示存证编号、链序号、块摘要短码。
- **溯源码**：按批次批量生成（1~500）、二维码预览/下载、复制公开链接、打开溯源页。
- **批次哈希链**、**召回通知**、个人中心。

### 检测机构 `INSPECTOR`

- 主体档案、检测报告上传（multipart：`batchId, reportNo, reportName, inspectedAt, conclusion, itemsJson, file`）、报告列表/详情/下载、召回通知。
- 后端 `/api/stages` 当前仅允许 FARMER / ENTERPRISE / ADMIN，检测机构**不显示也不可访问**环节采集；路由守卫会跳转 403。

### 监管人员 `REGULATOR`

- 监管驾驶舱、主体审核、批次查询、检测报告核验、召回管理（发起/完成）、哈希链校验（支持文件级校验）、扫码记录、审计日志、召回通知。
- 发起召回时突出召回级别、状态、原因和通知投递/阅读状态；进行中召回使用警示色与徽标；顶部“进行中”数量取后端全局统计，不受当前页或筛选条件影响；通知接收方可从通知页直接打开完整召回单，权限仍由后端批次可见性校验。
- 批次列表的进行中召回警示数量取后端按当前用户可见范围统计的总数，不使用当前页行数；页面“刷新”会同时更新列表和该总数。

### 管理员 `ADMIN`

- 拥有产品、批次、环节、溯源码等业务管理入口，以及分类管理、账号角色与状态管理、密码重置、数据备份与校验、系统信息、审计日志。
- 因后端要求环节录入人必须关联主体，管理员账号可查看环节与存证，但无法代为录入，页面会给出明确提示。

---

## 五、权限设计（路由 / 菜单 / 按钮三级）

- **路由**：`src/router/index.ts` 的 `meta.requiresAuth` 与 `meta.roles`，未登录跳转 `/login?redirect=...`，无权限跳转 `/403`。
- **菜单**：`src/constants/nav.ts` 每项配置 `roles`，`AppLayout` 使用 `auth.hasAnyRole` 过滤；同一菜单可按角色显示不同标题（如“我的批次 / 批次查询”）。
- **按钮**：`src/composables/usePermission.ts` 统一能力映射（`can.createBatch`、`can.writeStages`、`can.verifyInspection` 等），页面与组件按能力隐藏/禁用。
- 后端仍是最终鉴权方；前端 403 会展示后端返回的具体提示（例如“当前主体未获得该环节的录入授权”）。

### 与后端实际权限的差异说明

- `SubjectController`：监管/管理员可读主体列表；主体账号只能维护 `mine`。因此**经营主体在授权参与方时无法检索其他主体**，页面采用“填写参与方主体编号”的方式，或由监管/管理员代为授权（可检索）。
- `StageController`：写操作仅 `FARMER,ENTERPRISE,ADMIN`；检测机构完全不可调用 `/api/stages`。
- `SystemController`：控制器级标注 `[Authorize(Roles = "ADMIN")]`，因此 `/api/system/audit-logs` 实际要求管理员（即使 action 上写了 `REGULATOR,ADMIN`）。前端保留监管入口，并在页面明确提示该后端限制；未修改后端代码。
- `GET /api/products` 对非监管账号只返回启用产品：农户下架产品后该产品会从管理列表消失，需管理员重新上架（页面在确认框中已提示）。

---

## 六、接口与请求层实现

### 统一响应与错误

- `ApiResponse<T> = { success, message, data, code }`，Axios 响应拦截器成功时直接解包 `data`。
- 分页统一 `PagedResult<T> = { items, total, pageIndex, pageSize, totalPages }`，前端分页全部与服务端联动。
- 业务异常转换为 `ApiError`，优先展示后端 `message`，并映射 HTTP 401/403/404/409/413/429/500；业务码 1001、1003、1014、2001~2005 均有兜底文案。
- 网络不可用时提示后端地址与启动检查。

### 双令牌自动刷新

`src/api/http.ts`：

1. 请求拦截器附加 `Authorization: Bearer <accessToken>`。
2. 响应为 401 且非登录/刷新接口时，单飞调用 `POST /api/auth/refresh`（`refreshToken` 只在请求体中发送，绝不放入 URL）。
3. 刷新成功 → 更新双令牌 → 重放原请求一次。
4. 刷新失败 → 清空本地令牌/Pinia 状态 → 跳转登录（保留 `redirect`）。

### 上传与下载

- 上传统一使用 `multipart/form-data`，由浏览器生成 boundary；资质上传字段 `files`，环节附件字段 `file`，检测报告表单同名字段。
- 下载一律以 `responseType: 'blob'` 获取，解析 `Content-Disposition`（含 `filename*=UTF-8''`）后触发浏览器下载；错误响应为 JSON Blob 时会解析为可读错误。

### 枚举与日期

- 请求全部提交数值枚举；页面优先展示后端 `xxxText`。
- 日期展示按本地时区格式化；提交时间统一转为 ISO UTC 字符串（后端 `DateTime` 无偏移时按 UTC 处理）。

### 安全展示

- 不在页面展示 accessToken / refreshToken、用户 Id、完整哈希、完整证件号/手机号。
- 哈希统一截断展示（`shortHash`），并注明“完整摘要仅用于后端校验”。
- 公开溯源页不渲染附件下载地址。

---

## 七、目录结构

```text
Code/frontend
├─ .env.development / .env.example
├─ index.html
├─ package.json
├─ tsconfig.json
├─ vite.config.ts
├─ README.md
└─ src
   ├─ api                 # axios 实例与按业务拆分的接口、类型、错误处理
   │  ├─ http.ts / error.ts / tokens.ts / types.ts
   │  ├─ auth.ts subject.ts product.ts batch.ts stage.ts trace.ts
   │  ├─ inspection.ts recall.ts chain.ts statistics.ts system.ts
   │  └─ index.ts
   ├─ components
   │  ├─ layout/AppLayout.vue PublicLayout.vue BrandLogo.vue
   │  ├─ PageTable.vue StatusTag.vue FileUploader.vue QrCodeDialog.vue
   │  ├─ JsonPayloadEditor.vue PayloadRenderer.vue ChainPanel.vue ChartPanel.vue InfoTip.vue
   │  ├─ EmptyState.vue ErrorState.vue ConfirmDialog.vue PageHeader.vue
   │  └─ selectors/BatchSelect.vue ProductSelect.vue SubjectSelect.vue
   ├─ composables         # usePagedList / usePermission / useConfirm
   ├─ constants           # 枚举字典、角色、导航、payload 字段模板
   ├─ router/index.ts
   ├─ stores/auth.ts notification.ts
   ├─ styles/index.css
   ├─ utils               # 格式化、校验、JSON、查询参数
   ├─ views
   │  ├─ public/          # 首页、溯源查询、公开产品
   │  ├─ auth/            # 登录、注册
   │  ├─ account/         # 个人中心、主体档案、召回通知
   │  ├─ product/ batch/ stage/ trace/ chain/ inspection/ recall/
   │  │  └─ 各业务模块；batch/ 含批次列表、详情与批次参与方
   │  ├─ regulation/      # 驾驶舱、主体审核、扫码记录、审计日志
   │  ├─ system/          # 账号、备份、系统信息
   │  └─ error/           # 403 / 404
   ├─ App.vue / main.ts / config.ts / env.d.ts
```

---

## 八、关键交互说明

- **PageTable**：统一提供查询区、工具栏、加载骨架、空态、错误重试与服务端分页；总数、页码、每页条数均来自后端。
- **StatusTag**：审核、召回级别/状态、检测结论/核验、溯源校验、环节状态、用户状态、角色等统一色板。
- **FileUploader**：前端校验扩展名（jpg/jpeg/png/webp/pdf）与大小（图片 5MB、PDF 10MB），展示文件名、类型、大小、摘要、时间，支持下载/删除。
- **JsonPayloadEditor**：可视化键值编辑（文本/数字/布尔）+ 原始 JSON 双模式，JSON 格式化、根节点对象校验、20000 字符限制，并按环节类型提供推荐字段模板；顶层含嵌套对象、数组或 null 时自动留在原始 JSON 模式，避免可视化重建改变数据类型；重复字段名或“有值但字段名为空”会标记错误并阻止保存/提交，错误未修正前也不能切换到原始模式丢弃未应用输入；空数字字段不会写入 JSON，避免生成 null 导致下次只能使用原始模式。
- **QrCodeDialog**：渲染后端 `qrContent`，支持复制内容与下载 PNG 二维码。
- **InfoTip**：黄色警告样式图标按钮，悬停提示“查看提示”，点击弹出说明弹窗；各业务页的补充说明统一使用该组件，避免长篇提示长期占据页面。
- **ChainPanel**：链式时间轴展示 `seqNo / bizTypeText / evidenceNo / payloadHash / prevHash / blockHash / createdAt`（哈希截断），并支持 `verifyFiles` 与汇总校验报告。
- **ConfirmDialog / useConfirm**：删除、撤销、召回完成、账号启停、重置密码等破坏性操作二次确认。

---

## 九、构建与测试结果

- `npm install`：通过。
- `npm run type-check`（`vue-tsc --noEmit`）：通过，无 TypeScript 错误。
- `npm run build`：通过（Vite 6 生产构建）。
- 页面渲染冒烟测试（无头 Chrome + 本地 Mock API）：
  - 管理员登录后驾驶舱、批次列表、批次详情全部 Tab、哈希链、主体审核、检测报告、召回、审计日志、账号、备份、系统信息均正常渲染；
  - 农户登录后个人中心、主体档案、产品、批次、环节采集、溯源码、通知正常渲染；
  - 消费者 / 检测机构菜单与路由守卫符合预期：消费者访问 `/subjects/mine`、检测机构访问 `/stages/edit` 均跳转 `/403`；
  - 公开溯源结果、验证存证抽屉、无效溯源码异常态、移动端侧边栏均正常；
  - 浏览器控制台无运行时报错。

> 由于仓库 `appsettings.json` 的连接字符串与 JWT 密钥被清空，本次未启动真实后端；上述冒烟测试使用临时 Mock API 验证前端交互与渲染，所有请求路径、字段与错误处理均按后端 DTO / Controller 实现对接。配置后端后可直接联调。

---

## 十、常见问题

1. **页面提示“无法连接后端服务”**：确认后端已在 `http://localhost:5052` 启动，且 `VITE_API_BASE_URL` 正确；检查后端 `Security:AllowedOrigins` 是否包含前端地址。
2. **登录提示验证码错误**：验证码一次性使用，失败后页面会自动刷新；请勿重复提交同一验证码。
3. **主体注册后无法登录**：主体账号默认待审核，需监管人员审核通过。
4. **农户无法给批次添加参与方**：后端未向经营主体开放主体检索接口，请填写参与方提供的主体编号，或让监管/管理员代为授权。
5. **管理员无法录入环节**：后端要求录入人必须关联主体并获批次角色授权，请使用农户/企业账号。
6. **二维码扫描打开的是后端地址或 localhost**：后端 `Security:PublicBaseUrl` 决定 `qrContent`，默认已指向前端 `http://localhost:5173`；生产环境必须配置消费者可访问的前端地址，使用 localhost 时后端会拒绝启动。二维码弹窗会展示实际地址，localhost 仅限本机调试。
