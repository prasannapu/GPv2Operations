import type { OperationsTriageResult } from '../api/types'
import { tokens } from '../theme'
import type { InvestigationDecision } from './session'

export type KbStepDetails = {
  why: string[]
  causes: string[]
  evidence: string[]
  escalation: string[]
  operational: string[]
  technical: string[]
}

export function getUniqueStepDetails(steps: OperationsTriageResult['investigationPath']): KbStepDetails[] {
  const seen = new Set<string>()
  return steps.map((step) => {
    const details: KbStepDetails = { why: [], causes: [], evidence: [], escalation: [], operational: [], technical: [] }
    const candidates = [
      { text: step.purpose, group: 'why' as const },
      { text: step.ifFailed, group: 'conditional' as const },
      { text: step.ifPassed, group: 'operational' as const },
    ]
    for (const candidate of candidates) {
      const text = candidate.text.trim()
      const normalized = normalizeStepText(text)
      if (!text || seen.has(normalized)) continue
      if (normalized === normalizeStepText(step.title) || normalized === normalizeStepText(step.detail)) continue
      if (/documented step from|apply this documented|kb article|continue to (the )?(next|validation|verification|resolution)|record the verified result|follow the corrective action documented|record the mismatch and route it to the team that owns|send the failed check.*timestamp/i.test(text)) continue
      seen.add(normalized)

      if (candidate.group === 'why') {
        details.why.push(text)
      } else if (/\b(escalat|route to|owning team|supporting evidence)\b/i.test(text)) {
        details.escalation.push(text)
      } else if (/\b(capture|record|include|provide|evidence|ids?|timestamp|logs?|correlation)\b/i.test(text)) {
        details.evidence.push(text)
      } else if (/\b(missing|not visible|not retrieved|does not|failed|failure|unable|incorrect|invalid|rejected|mismatch|excluded)\b/i.test(text)) {
        details.causes.push(text)
      } else {
        details.operational.push(text)
      }
    }
    return details
  })
}

export function getRecommendedStepIndex(
  path: OperationsTriageResult['investigationPath'],
  index: number,
  outcome: InvestigationDecision,
): number {
  const afterCurrent = path.slice(index + 1)
  if (outcome === 'issue') {
    const escalationOffset = afterCurrent.findIndex((step) => /escalat|handoff/i.test(`${step.phase} ${step.title} ${step.detail}`))
    if (escalationOffset >= 0) return index + 1 + escalationOffset
  }
  if (outcome === 'technical') {
    const technicalOffset = afterCurrent.findIndex((step) => getStepCardType(step.phase, step.title, step.detail).label === 'Technical Check')
    if (technicalOffset >= 0) return index + 1 + technicalOffset
  }
  return index < path.length - 1 ? index + 1 : -1
}

export function getOutcomeGuidance(
  step: OperationsTriageResult['investigationPath'][number],
  outcome: InvestigationDecision,
  nextIndex: number,
  path: OperationsTriageResult['investigationPath'],
  escalationTeam: string,
  expectedOutcome: string,
): string {
  if (outcome === 'verified') {
    return nextIndex >= 0
      ? `Marked as verified. Review the result above, then continue to STEP ${nextIndex + 1}: ${getStepName(path[nextIndex].title, path[nextIndex].detail)} when ready.`
      : `All investigation steps are verified. Review the investigation summary for the recommended resolution: ${expectedOutcome}.`
  }
  if (outcome === 'issue') {
    return nextIndex >= 0
      ? `Issue recorded at STEP ${step.step}. Review the corrective guidance above, then continue to STEP ${nextIndex + 1}: ${getStepName(path[nextIndex].title, path[nextIndex].detail)}${escalationTeam ? ` (owner: ${escalationTeam})` : ''} when ready.`
      : `Issue recorded at STEP ${step.step}. Escalate to ${escalationTeam || 'the owning support team'} with the failed check, observed result, affected scope, and timestamp.`
  }
  return nextIndex >= 0
    ? `Technical validation requested at STEP ${step.step}. Review the technical guidance below, then continue to STEP ${nextIndex + 1}: ${getStepName(path[nextIndex].title, path[nextIndex].detail)} when ready.`
    : `Technical validation requested at STEP ${step.step}. Review the technical guidance below and capture the relevant evidence${escalationTeam ? ` for ${escalationTeam}` : ''}.`
}

export function getStepName(title: string, detail: string): string {
  const fullTitle = title.trim()
  if (fullTitle.toLowerCase() !== detail.trim().toLowerCase()) return fullTitle

  const focus = fullTitle
    .replace(/^(?:please\s+)?(?:check|verify|confirm|review|compare|trace|validate|inspect|identify|determine|ensure|select|open|navigate|submit|raise|record|capture)\b/i, '')
    .replace(/^[\s:,-]+/, '')
    .split(/\s+/)
    .filter((word) => !/^(the|a|an|to|that|whether|if|is|are|for|of|with|and|in|on|from|by)$/i.test(word))
    .slice(0, 4)
  if (focus.length === 0) return 'Review KB Investigation Step'
  return focus.map((word) => `${word.charAt(0).toUpperCase()}${word.slice(1)}`).join(' ')
}

export function getStepCardType(phase: string, title: string, detail: string): { label: string; color: string } {
  if (/escalat/i.test(phase)) return { label: 'Escalation', color: tokens.warning }
  if (/resolut|recover|remediat/i.test(phase)) return { label: 'Resolution', color: tokens.success }
  if (/\b(api|sql|database|query|http|endpoint|log|trace|service bus|technical)\b/i.test(`${title} ${detail}`)) {
    return { label: 'Technical Check', color: tokens.danger }
  }
  return { label: 'Validation', color: tokens.primary }
}

function normalizeStepText(text: string): string {
  return text.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim()
}
