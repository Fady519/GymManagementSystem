import { apiClient } from "@/lib/api-client";
import type {
  SaveTrainerRequest,
  TemporaryPasswordRequest,
  TrainerResponse,
  TrainerResponsePagedResult,
  TrainerWithAccountResponse,
} from "@/types";

export type TrainerListParams = {
  search: string;
  categoryId: number | null;
  page: number;
  pageSize: number;
};

/** GET /api/trainers (admin): sorted by name, searched and paged by the API. */
export async function getTrainers(params: TrainerListParams): Promise<TrainerResponsePagedResult> {
  const response = await apiClient.get<TrainerResponsePagedResult>("/api/trainers", {
    params: {
      search: params.search || undefined,
      categoryId: params.categoryId ?? undefined,
      page: params.page,
      pageSize: params.pageSize,
    },
  });
  return response.data;
}

/**
 * POST /api/trainers (admin). Also creates the trainer's login: with temporaryPassword set, the
 * trainer logs in with it (and must change it); otherwise they get an invite email to choose a
 * password. inviteSent = false + inviteLink means the email failed and the link can be shared.
 */
export async function createTrainer(body: SaveTrainerRequest): Promise<TrainerWithAccountResponse> {
  const response = await apiClient.post<TrainerWithAccountResponse>("/api/trainers", body);
  return response.data;
}

/** PUT /api/trainers/{id} (admin). Their login's email and name are updated too. */
export async function updateTrainer(
  id: number,
  body: SaveTrainerRequest,
): Promise<TrainerResponse> {
  const response = await apiClient.put<TrainerResponse>(`/api/trainers/${id}`, body);
  return response.data;
}

/** DELETE /api/trainers/{id} (admin). Also disables their login. 409 while they have upcoming classes. */
export async function deleteTrainer(id: number): Promise<void> {
  await apiClient.delete(`/api/trainers/${id}`);
}

/**
 * POST /api/trainers/{id}/account (admin): send (or resend) the invite. 409 once they set a password.
 * inviteLink is set only when the email could not be sent, so the admin can share it themselves.
 */
export async function sendTrainerInvite(id: number): Promise<TrainerWithAccountResponse> {
  const response = await apiClient.post<TrainerWithAccountResponse>(`/api/trainers/${id}/account`);
  return response.data;
}

/**
 * POST /api/trainers/{id}/account/temporary-password (admin): creates the login if needed, or
 * resets a forgotten password. The trainer must change it the first time they log in.
 */
export async function setTrainerTemporaryPassword(
  id: number,
  password: string,
): Promise<TrainerWithAccountResponse> {
  const body: TemporaryPasswordRequest = { password };
  const response = await apiClient.post<TrainerWithAccountResponse>(
    `/api/trainers/${id}/account/temporary-password`,
    body,
  );
  return response.data;
}

/** PUT /api/trainers/{id}/photo as multipart/form-data (field "photo"; JPG, PNG or WEBP, max 2 MB). */
export async function uploadTrainerPhoto(id: number, file: File): Promise<TrainerResponse> {
  const form = new FormData();
  form.append("photo", file);
  const response = await apiClient.put<TrainerResponse>(`/api/trainers/${id}/photo`, form);
  return response.data;
}

/** DELETE /api/trainers/{id}/photo. */
export async function deleteTrainerPhoto(id: number): Promise<void> {
  await apiClient.delete(`/api/trainers/${id}/photo`);
}
