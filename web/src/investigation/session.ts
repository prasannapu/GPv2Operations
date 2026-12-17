import type { OperationsTriageResult } from '../api/types'

export type InvestigationDecision = 'verified' | 'issue' | 'technical'
export type InvestigationMode = 'guided' | 'expert'

export interface InvestigationSession {
  issue: string
  result: OperationsTriageResult | null
  stepOutcomes: Record<number, InvestigationDecision>
  mode: InvestigationMode
  activeStepIndex: number
  visitedThrough: number
  lastDecision: { stepIndex: number; outcome: InvestigationDecision } | null
}

export function createInvestigationSession(issue = ''): InvestigationSession {
  return {
    issue,
    result: null,
    stepOutcomes: {},
    mode: 'guided',
    activeStepIndex: 0,
    visitedThrough: 0,
    lastDecision: null,
  }
}

export function hasInvestigationProgress(session: InvestigationSession): boolean {
  return Boolean(session.result || session.issue.trim())
}
