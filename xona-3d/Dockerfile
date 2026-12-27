FROM python:3.12-slim
WORKDIR /app
COPY server/ server/
COPY web/ web/
COPY panel/ panel/
# The database lives on a volume mounted at /data, or every new version would begin with empty rooms
ENV HOST=0.0.0.0 DB_PATH=/data/rooms.db TRUST_PROXY=1 PYTHONUNBUFFERED=1
CMD ["python", "server/both.py"]
