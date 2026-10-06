FROM python:3.12-slim
RUN pip install --no-cache-dir openpyxl==3.1.5 pillow==11.3.0 requests==2.32.5
ENV PYTHONIOENCODING=utf-8
COPY . /job/
RUN sed -i 's/\r$//' /job/run.sh && chmod +x /job/run.sh
ENTRYPOINT ["/job/run.sh"]
