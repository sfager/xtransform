<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:for-each select="library/book"><xsl:value-of select="title"/><xsl:text> | </xsl:text><xsl:value-of select="@year"/><xsl:text>
</xsl:text></xsl:for-each><xsl:value-of select="library/note"/></xsl:template>
</xsl:stylesheet>
