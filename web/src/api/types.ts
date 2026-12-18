export interface OperationsCountPoint {
  label: string
  count: number
}

export interface OperationsTrendPoint {
  period: string
  total: number
}

export interface OperationsTheme {
  key: string
  title: string
  module: string
  moduleKey: string
  category: string
  occurrences: number
  trend: string
  escalationTeam: string
  resolutionCategory: string
  investigationAreas: string[]
}

export interface OperationsDashboard {
  investigationPlaybooks: number
  incidentsAnalysed: number
  modulesCovered: number
  recurringThemes: number
  automationCandidates: number
  escalationTeams: number
  p1Readiness: number
  topModules: OperationsCountPoint[]
  topCategories: OperationsCountPoint[]
  resolutionMix: OperationsCountPoint[]
  incidentTrend: OperationsTrendPoint[]
  topThemes: OperationsTheme[]
  generatedAt: string
}

export interface OperationsModuleCard {
  key: string
  name: string
  purpose: string
  incidentCount: number
  themeCount: number
  manualActivityCount: number
  automationCandidateCount: number
  p1Readiness: number
  escalationTeam: string
  dependencies: string[]
  investigationPlaybooks: string[]
}

export interface OperationsThemeExplorer {
  items: OperationsTheme[]
  total: number
  modules: string[]
  categories: string[]
  trends: string[]
  generatedAt: string
}

export interface OperationsReference {
  title: string
  description: string
  status: string
}

export interface OperationsAutomationOpportunity {
  key: string
  module: string
  moduleKey: string
  currentActivity: string
  currentManualEffort: string
  estimatedReducedEffort: string
  potentialTimeSaved: string
  supportImpact: string
  occurrences: number
  suggestedOpportunity: string
  expectedBenefit: string
  priority: string
  readiness: string
  evidenceBasis: string
}

export interface OperationsIntelligence {
  topIncidentCategories: OperationsCountPoint[]
  topRepeatedInvestigations: OperationsTheme[]
  topEscalationPaths: OperationsCountPoint[]
  topManualActivities: OperationsAutomationOpportunity[]
  topResolutionCategories: OperationsCountPoint[]
  incidentTrends: OperationsTrendPoint[]
  investigationAreaMix: OperationsCountPoint[]
  generatedAt: string
}

export interface AutomationDiscovery {
  opportunities: OperationsAutomationOpportunity[]
  totalActivities: number
  totalOccurrences: number
  highPriorityCount: number
  byModule: OperationsCountPoint[]
  generatedAt: string
}

export interface P1Module {
  key: string
  name: string
  escalationTeam: string
  incidentCount: number
  p1Readiness: number
  dependencies: string[]
  monitoringSources: string[]
  runbooks: string[]
  previousSimilarIncidentThemes: OperationsTheme[]
  commonFailureAreas: string[]
  standardInvestigationFlow: string[]
}

export interface P1CommandCenter {
  modules: P1Module[]
  modulesCovered: number
  averageReadiness: number
  notice: string
  generatedAt: string
}

export interface InvestigationPlaybook {
  key: string
  title: string
  kind: string
  domain: string
  escalationTeam: string
  investigationFlow: string[]
  commonOutcomes: string[]
  technicalValidation: string[]
}

export interface ModuleOverview {
  purpose: string
  systemContext: string
  dependencies: string[]
  businessFunctions: string[]
}

export interface ModuleOperations {
  monitoring: OperationsReference[]
  dashboards: OperationsReference[]
  alerts: OperationsReference[]
  reports: OperationsReference[]
  runbooks: OperationsReference[]
}

export interface ModuleSupportKnowledge {
  commonIncidentTypes: OperationsTheme[]
  l1Checks: string[]
  l2Checks: string[]
  knownGaps: string[]
  lessonsLearned: string[]
  validationProcesses: string[]
}

export interface ModuleIncidentIntelligence {
  frequentRcaCategories: OperationsCountPoint[]
  frequentResolutionCategories: OperationsCountPoint[]
  similarIncidentThemes: OperationsTheme[]
  trends: OperationsTrendPoint[]
}

export interface ModuleAutomation {
  manualActivities: OperationsAutomationOpportunity[]
  repeatedInvestigations: OperationsTheme[]
  opportunities: OperationsAutomationOpportunity[]
}

export interface OperationsModuleDetail {
  summary: OperationsModuleCard
  overview: ModuleOverview
  operations: ModuleOperations
  supportKnowledge: ModuleSupportKnowledge
  incidentIntelligence: ModuleIncidentIntelligence
  automation: ModuleAutomation
}

export interface OperationsQuickSelect {
  moduleKey: string
  label: string
  incidentCount: number
  topInvestigationArea: string
  topResolutionCategory: string
  commonInvestigationAreas: string[]
}

export interface OperationsInvestigationStep {
  step: number
  phase: string
  title: string
  detail: string
  purpose: string
  expectedResult: string
  ifFailed: string
  ifPassed: string
}

export interface OperationsTechnicalEvidence {
  title: string
  content: string
  format: string
}

export interface OperationsScreenshot {
  title: string
  url: string
  altText: string
}

export interface OperationsTriageResult {
  issueType: string
  issueSummary: string
  symptoms: string[]
  relatedModule: string
  moduleKey: string
  confidence: string
  incidentVolume: number
  investigationDifficulty: string
  guidanceNotice: string
  investigationPath: OperationsInvestigationStep[]
  mostCommonOutcomes: OperationsCountPoint[]
  escalationTeam: string
  escalationCondition: string
  expectedOutcome: string
  commonResolutionCategories: OperationsCountPoint[]
  similarIncidentThemes: OperationsTheme[]
  relatedAutomationOpportunities: OperationsAutomationOpportunity[]
  technicalEvidence: OperationsTechnicalEvidence[]
  screenshots?: OperationsScreenshot[]
  relatedPlaybooks: InvestigationPlaybook[]
}

export interface CopilotChatTurn {
  role: 'user' | 'assistant'
  content: string
}

export interface CopilotChatSource {
  reference: string
  title: string
  kind: string
  articleNumber?: string | null
  articleVersion?: string | null
}

export interface KnowledgeArticleDetails {
  number: string
  version: string
  title: string
  workflowStatus: string
  category: string
  author: string
  lastUpdated: string
  content: string
  hasGuidedInvestigation: boolean
  guidedInvestigationTitle: string | null
  guidedInvestigationUnavailableReason: string | null
}

export interface CopilotChatResponse {
  reply: string
  model: string
  sources: CopilotChatSource[]
  followUps: string[]
}

export interface CopilotChatStreamEvent {
  type: 'metadata' | 'token' | 'done' | 'error'
  text?: string
  model?: string
  sources?: CopilotChatSource[]
  followUps?: string[]
  error?: string
}

export interface ThemeQuery {
  module?: string
  category?: string
  trend?: string
  search?: string
  page?: number
  pageSize?: number
}
